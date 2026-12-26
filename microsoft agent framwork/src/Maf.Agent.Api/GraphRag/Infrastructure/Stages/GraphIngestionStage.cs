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

        try
        {
            // استخراجِ هر chunk با LLM و ثبتِ گره/یال/منشأ از طریقِ persister. گره‌ها و یال‌ها
            // در همان DbContext ردیابی می‌شوند و در SaveChanges نهایی به‌صورت اتمی (کنارِ Outbox
            // و وضعیتِ ingestion) ذخیره می‌شوند.
            long tokenUsage = 0;

            if (extractor.IsEnabled)
            {
                foreach (GraphIngestionChunk chunk in chunks)
                {
                    GraphExtractionResult extraction =
                        await extractor.ExtractAsync(chunk.Content, cancellationToken);
                    tokenUsage += extraction.Tokens;

                    await persister.PersistChunkAsync(
                        documentId,
                        chunk.Id,
                        ComputeChunkHash(chunk.NormalizedContent),
                        extraction,
                        cancellationToken);
                }
            }

            ingestion.Complete(
                contentHash,
                tokenUsage,
                persister.NodeCount,
                persister.EdgeCount,
                timeProvider.GetUtcNow());
            await dbContext.SaveChangesAsync(cancellationToken);

            logger.LogInformation(
                "Graph ingestion for document {DocumentId} completed: {Nodes} nodes, {Edges} edges, {Tokens} tokens.",
                documentId,
                persister.NodeCount,
                persister.EdgeCount,
                tokenUsage);
        }
        catch (Exception exception) when (
            exception is not OperationCanceledException ||
            !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                exception,
                "Graph ingestion failed for document {DocumentId}; the document remains ready.",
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

        // مرحله کارِ استخراج را انجام داد (حتی اگر داخلش مهار شده باشد)؛ شکستِ گرافِ خودِ
        // سند در GraphDocumentIngestion ثبت می‌شود، نه به‌عنوانِ شکستِ مرحله در pipeline.
        // نشانه بگذار تا مرحلهٔ dedup فقط وقتی اجرا شود که استخراجِ تازه‌ای رخ داده باشد.
        context.Set(new GraphExtractionPerformed());
        return IngestionStageOutcome.Worked;
    }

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
