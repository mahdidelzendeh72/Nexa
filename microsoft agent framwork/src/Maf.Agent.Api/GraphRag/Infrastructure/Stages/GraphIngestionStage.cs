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
/// مرحلهٔ گراف در pipelineِ واحد: وضعیتِ <see cref="GraphDocumentIngestion"/> را مدیریت
/// می‌کند، chunkها را می‌خواند و (در قدم‌های بعد) موجودیت/رابطه استخراج و ذخیره می‌کند.
/// شکستِ گراف را خودش مهار و علامت می‌زند تا آماده‌بودنِ سند (Ready) خراب نشود.
/// </summary>
internal sealed class GraphIngestionStage(
    ApplicationDbContext dbContext,
    IGraphEntityExtractor extractor,
    IGraphExtractionPersister persister,
    TimeProvider timeProvider,
    ILogger<GraphIngestionStage> logger)
    : IIngestionStage
{
    public int Order => IngestionStageOrder.GraphExtract;

    public async Task ExecuteAsync(
        IngestionContext context,
        CancellationToken cancellationToken)
    {
        Guid documentId = context.DocumentId;

        GraphDocumentIngestion? ingestion = await dbContext.GraphDocumentIngestions
            .SingleOrDefaultAsync(item => item.DocumentId == documentId, cancellationToken);
        if (ingestion is null)
        {
            ingestion = GraphDocumentIngestion.Create(documentId, timeProvider.GetUtcNow());
            dbContext.GraphDocumentIngestions.Add(ingestion);
        }
        else if (ingestion.Status == GraphIngestionStatus.Completed)
        {
            // باز-استخراج (تشخیصِ تغییر) در فازِ بعد انجام می‌شود.
            return;
        }

        ingestion.StartProcessing(timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);

        try
        {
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
