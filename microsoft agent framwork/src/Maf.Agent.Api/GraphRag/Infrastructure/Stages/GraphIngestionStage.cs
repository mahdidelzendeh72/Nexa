using System.Security.Cryptography;
using System.Text;
using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.Ingestion.Application;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.GraphRag.Infrastructure.Stages;

/// <summary>نمایِ سبکِ یک chunk برای استخراجِ گراف.</summary>
internal sealed record GraphIngestionChunk(
    long Id,
    int Ordinal,
    string Content,
    string NormalizedContent);

/// <summary>
/// نشانگرِ context: وقتی مرحلهٔ گراف در این اجرا واقعاً (باز)استخراج کرد ست می‌شود تا
/// مرحلهٔ dedup بداند کارِ تازه‌ای انجام شده و بیهوده LLM صدا نزند.
/// </summary>
internal sealed record GraphExtractionPerformed;

/// <summary>
/// مرحلهٔ گراف در pipelineِ واحد: وضعیتِ <see cref="GraphDocumentIngestion"/> را مدیریت
/// می‌کند، chunkها را می‌خواند و (در قدم‌های بعد) موجودیت/رابطه استخراج و ذخیره می‌کند.
/// شکستِ گراف را خودش مهار و علامت می‌زند تا آماده‌بودنِ سند (Ready) خراب نشود.
/// </summary>
internal sealed class GraphIngestionStage(
    ApplicationDbContext dbContext,
    IGraphEntityExtractor extractor,
    IGraphExtractionPersister persister,
    IGraphDocumentCleaner cleaner,
    TimeProvider timeProvider,
    ILogger<GraphIngestionStage> logger)
    : IIngestionStage
{
    public int Order => IngestionStageOrder.GraphExtract;

    public async Task<IngestionStageOutcome> ExecuteAsync(
        IngestionContext context,
        CancellationToken cancellationToken)
    {
        Guid documentId = context.DocumentId;

        GraphDocumentIngestion? ingestion = await dbContext.GraphDocumentIngestions
            .SingleOrDefaultAsync(item => item.DocumentId == documentId, cancellationToken);

        List<GraphIngestionChunk> chunks = await dbContext.KnowledgeChunks
            .AsNoTracking()
            .Where(chunk => chunk.DocumentId == documentId)
            .OrderBy(chunk => chunk.Ordinal)
            .Select(chunk => new GraphIngestionChunk(
                chunk.Id,
                chunk.Ordinal,
                chunk.Content,
                chunk.NormalizedContent))
            .ToListAsync(cancellationToken);

        string contentHash = ComputeHash(chunks);

        if (ingestion is { Status: GraphIngestionStatus.Completed } &&
            string.Equals(ingestion.ContentHash, contentHash, StringComparison.Ordinal))
        {
            // محتوا تغییر نکرده؛ کارِ اضافه لازم نیست.
            return IngestionStageOutcome.Skipped;
        }

        if (ingestion is { Status: GraphIngestionStatus.Completed })
        {
            // محتوا عوض شده؛ اول سهمِ قبلیِ سند از گراف پاک و سپس از نو استخراج می‌شود.
            // cleanup خودش به‌صورتِ اتمی commit می‌کند تا استخراجِ تازه از یک حالتِ پاک شروع شود.
            logger.LogInformation(
                "Graph content changed for document {DocumentId}; cleaning up the previous contribution before re-extraction.",
                documentId);
            await cleaner.CleanupAsync(documentId, cancellationToken);
        }

        if (ingestion is null)
        {
            ingestion = GraphDocumentIngestion.Create(documentId, timeProvider.GetUtcNow());
            dbContext.GraphDocumentIngestions.Add(ingestion);
        }

        // شروع یا شروعِ دوباره (ترمیمِ اجرای نیمه‌تمامِ Processing/Failed).
        ingestion.StartProcessing(timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);

        bool extractedAny = false;
        List<int> failedOrdinals = [];
        long tokenUsage = 0;

        try
        {
            // هر chunk به‌صورتِ مستقل استخراج و بلافاصله ذخیره می‌شود؛ شکستِ یک chunk کلِ
            // سند را بی‌اثر نمی‌کند و کارِ chunkهای موفق ماندگار می‌ماند. در اجرای مجدد،
            // chunkهایی که قبلاً ثبت شده‌اند (از روی GraphSourceLink با همان hash) رد می‌شوند.
            if (extractor.IsEnabled)
            {
                foreach (GraphIngestionChunk chunk in chunks)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string chunkHash = ComputeChunkHash(chunk.NormalizedContent);
                    bool alreadyPersisted = await dbContext.GraphSourceLinks.AnyAsync(
                        link => link.DocumentId == documentId &&
                            link.ChunkId == chunk.Id &&
                            link.SourceHash == chunkHash,
                        cancellationToken);
                    if (alreadyPersisted)
                    {
                        // این chunk در اجرای قبلی ثبت شده؛ دوباره LLM صدا نمی‌زنیم.
                        extractedAny = true;
                        continue;
                    }

                    try
                    {
                        GraphExtractionResult extraction =
                            await extractor.ExtractAsync(chunk.Content, cancellationToken);
                        tokenUsage += extraction.Tokens;

                        await persister.PersistChunkAsync(
                            documentId,
                            chunk.Id,
                            chunkHash,
                            extraction,
                            cancellationToken);
                        await dbContext.SaveChangesAsync(cancellationToken);
                        extractedAny = true;
                    }
                    catch (Exception chunkException) when (
                        chunkException is not OperationCanceledException ||
                        !cancellationToken.IsCancellationRequested)
                    {
                        failedOrdinals.Add(chunk.Ordinal);
                        logger.LogWarning(
                            chunkException,
                            "Graph extraction failed for chunk {Ordinal} of document {DocumentId}; continuing with the remaining chunks.",
                            chunk.Ordinal,
                            documentId);

                        // تغییراتِ نیمه‌کارهٔ همین chunk را دور بریز و cacheِ resolve را ریست کن
                        // تا chunkهای بعدی از یک حالتِ پاک و از دیتابیس resolve کنند.
                        if (dbContext.ChangeTracker.HasChanges())
                        {
                            dbContext.ChangeTracker.Clear();
                            persister.Reset();
                        }
                    }
                }
            }

            // شمارشِ نهایی را از دیتابیس می‌خوانیم (resume-safe): تعدادِ گره/یالِ متمایزی که
            // این سند برایشان شاهد (GraphSourceLink) دارد — شاملِ chunkهای اجرای قبلی.
            int nodeCount = await CountDistinctEntitiesAsync(
                documentId, GraphEntityKind.Node, cancellationToken);
            int edgeCount = await CountDistinctEntitiesAsync(
                documentId, GraphEntityKind.Edge, cancellationToken);

            dbContext.ChangeTracker.Clear();
            GraphDocumentIngestion current = await dbContext.GraphDocumentIngestions
                .SingleAsync(item => item.DocumentId == documentId, cancellationToken);

            if (current.Status == GraphIngestionStatus.Processing)
            {
                if (failedOrdinals.Count == 0)
                {
                    current.Complete(
                        contentHash,
                        tokenUsage,
                        nodeCount,
                        edgeCount,
                        timeProvider.GetUtcNow());
                    logger.LogInformation(
                        "Graph ingestion for document {DocumentId} completed: {Nodes} nodes, {Edges} edges, {Tokens} tokens.",
                        documentId,
                        nodeCount,
                        edgeCount,
                        tokenUsage);
                }
                else
                {
                    current.Fail(
                        $"استخراجِ {failedOrdinals.Count} چانک ناموفق ماند (ترتیب‌ها: {string.Join(", ", failedOrdinals)}). چانک‌های موفق ذخیره شدند؛ در پردازشِ مجدد ادامه می‌یابد.",
                        timeProvider.GetUtcNow());
                    logger.LogWarning(
                        "Graph ingestion for document {DocumentId} finished with {Failed} failed chunk(s); {Nodes} nodes, {Edges} edges persisted so far.",
                        documentId,
                        failedOrdinals.Count,
                        nodeCount,
                        edgeCount);
                }

                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }
        catch (Exception exception) when (
            exception is not OperationCanceledException ||
            !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                exception,
                "Graph ingestion failed unexpectedly for document {DocumentId}; the document remains ready.",
                documentId);

            dbContext.ChangeTracker.Clear();
            GraphDocumentIngestion? failed = await dbContext.GraphDocumentIngestions
                .SingleOrDefaultAsync(item => item.DocumentId == documentId, cancellationToken);
            if (failed is { Status: GraphIngestionStatus.Processing })
            {
                failed.Fail(exception.Message, timeProvider.GetUtcNow());
                await dbContext.SaveChangesAsync(cancellationToken);
            }
        }

        // مرحله کارِ استخراج را انجام داد (حتی اگر chunkهایی مهار شده باشند)؛ شکستِ گرافِ
        // خودِ سند در GraphDocumentIngestion ثبت می‌شود، نه به‌عنوانِ شکستِ مرحله در pipeline.
        // نشانه فقط وقتی گذاشته می‌شود که استخراجِ تازه‌ای رخ داده باشد تا dedup بیهوده LLM نزند.
        if (extractedAny)
        {
            context.Set(new GraphExtractionPerformed());
        }

        return IngestionStageOutcome.Worked;
    }

    private Task<int> CountDistinctEntitiesAsync(
        Guid documentId,
        GraphEntityKind entityKind,
        CancellationToken cancellationToken) =>
        dbContext.GraphSourceLinks
            .Where(link => link.DocumentId == documentId && link.EntityKind == entityKind)
            .Select(link => link.EntityId)
            .Distinct()
            .CountAsync(cancellationToken);

    private static string ComputeHash(IReadOnlyList<GraphIngestionChunk> chunks)
    {
        StringBuilder builder = new();
        foreach (GraphIngestionChunk chunk in chunks)
        {
            builder.Append(chunk.Ordinal).Append('\u001f')
                .Append(chunk.NormalizedContent).Append('\u001e');
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string ComputeChunkHash(string normalizedContent)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalizedContent));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
