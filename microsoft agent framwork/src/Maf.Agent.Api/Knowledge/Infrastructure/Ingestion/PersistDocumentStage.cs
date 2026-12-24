using Maf.Agent.Api.Data;
using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Knowledge.Application;
using Maf.Agent.Api.Knowledge.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>
/// chunkها و embeddingها را در یک تراکنش جایگزین می‌کند و سند را Ready می‌کند. این
/// مرحله همان منطقِ اتمیِ workerِ قبلیِ Knowledge است.
/// </summary>
internal sealed class PersistDocumentStage(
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
        IReadOnlyList<KnowledgeChunkDraft> drafts =
            context.Require<KnowledgeChunkDraftSet>().Drafts;
        KnowledgeEmbeddingBatch batch = context.Require<KnowledgeEmbeddingResult>().Batch;

        await using Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction transaction =
            await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await dbContext.KnowledgeEmbeddings
            .Where(embedding => embedding.Chunk.DocumentId == documentId)
            .ExecuteDeleteAsync(cancellationToken);
        await dbContext.KnowledgeChunks
            .Where(chunk => chunk.DocumentId == documentId)
            .ExecuteDeleteAsync(cancellationToken);

        List<KnowledgeChunk> chunks = drafts
            .Select(draft => KnowledgeChunk.Create(
                documentId,
                draft.Ordinal,
                draft.Content,
                draft.NormalizedContent,
                draft.TokenEstimate,
                draft.PageNumber,
                draft.SheetName,
                draft.Section))
            .ToList();
        dbContext.KnowledgeChunks.AddRange(chunks);
        await dbContext.SaveChangesAsync(cancellationToken);

        if (batch.Available)
        {
            DateTimeOffset embeddingsCreatedAt = timeProvider.GetUtcNow();
            for (int index = 0; index < chunks.Count; index++)
            {
                dbContext.KnowledgeEmbeddings.Add(KnowledgeEmbedding.Create(
                    chunks[index].Id,
                    batch.Model!,
                    batch.Vectors[index],
                    embeddingsCreatedAt));
            }
        }

        DateTimeOffset completedAt = timeProvider.GetUtcNow();
        state.Document.CompleteProcessing(
            chunks.Count,
            batch.Available ? batch.Model : null,
            completedAt);
        state.Attempt.Complete(completedAt);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return IngestionStageOutcome.Worked;
    }
}
