using Maf.Agent.Api.Data;
using Maf.Agent.Api.Ingestion.Application;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>
/// مرحلهٔ پایانیِ Knowledge: chunkها و embeddingها در مرحله‌های قبل نوشته شده‌اند؛ این
/// مرحله فقط شمار و مدل را از DB می‌خواند و سند را Ready (یا ReadyWithoutEmbedding)
/// می‌کند و تلاش را می‌بندد.
/// </summary>
internal sealed class FinalizeDocumentStage(
    ApplicationDbContext dbContext,
    TimeProvider timeProvider)
    : IIngestionStage
{
    public int Order => IngestionStageOrder.PersistDocument;

    public async Task<IngestionStageOutcome> ExecuteAsync(
        IngestionContext context,
        CancellationToken cancellationToken)
    {
        KnowledgeIngestionState? state = context.Get<KnowledgeIngestionState>();
        if (state is null)
        {
            return IngestionStageOutcome.Skipped;
        }

        Guid documentId = context.DocumentId;
        int chunkCount = await dbContext.KnowledgeChunks
            .CountAsync(chunk => chunk.DocumentId == documentId, cancellationToken);
        string? embeddingModel = await dbContext.KnowledgeEmbeddings
            .Where(embedding => embedding.Chunk.DocumentId == documentId)
            .Select(embedding => embedding.Model)
            .FirstOrDefaultAsync(cancellationToken);

        DateTimeOffset completedAt = timeProvider.GetUtcNow();
        state.Document.CompleteProcessing(chunkCount, embeddingModel, completedAt);
        state.Attempt.Complete(completedAt);
        await dbContext.SaveChangesAsync(cancellationToken);
        return IngestionStageOutcome.Worked;
    }
}
