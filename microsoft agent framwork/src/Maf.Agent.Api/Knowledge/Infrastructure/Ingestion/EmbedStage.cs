using Maf.Agent.Api.Data;
using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Knowledge.Application;
using Maf.Agent.Api.Knowledge.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>
/// برای chunkها embedding تولید و در DB می‌نویسد. اگر embeddingهای سند از قبل موجود
/// باشند (resume)، skip می‌کند. در نبودِ سرویسِ embedding، best-effort و اختیاری است
/// (چیزی نوشته نمی‌شود و سند بعداً ReadyWithoutEmbedding می‌شود).
/// </summary>
internal sealed class EmbedStage(
    ApplicationDbContext dbContext,
    IKnowledgeEmbeddingService embeddingService,
    TimeProvider timeProvider)
    : IIngestionStage
{
    private const int EmbeddingBatchSize = 32;

    public int Order => IngestionStageOrder.Embed;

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
        state.Attempt.BeginEmbedding();
        await dbContext.SaveChangesAsync(cancellationToken);

        bool embeddingsExist = await dbContext.KnowledgeEmbeddings
            .AnyAsync(embedding => embedding.Chunk.DocumentId == documentId, cancellationToken);
        if (embeddingsExist)
        {
            // کارِ این مرحله قبلاً انجام شده؛ Finalize وضعیت و مدل را از DB می‌خواند،
            // پس چیزی لازم نیست به context بازگردانده شود.
            return IngestionStageOutcome.Skipped;
        }

        IReadOnlyList<KnowledgeChunk> chunks =
            context.Require<PersistedChunkSet>().Chunks;

        KnowledgeEmbeddingBatch batch = await GenerateEmbeddingsAsync(
            [.. chunks.Select(chunk => chunk.Content)],
            cancellationToken);

        if (batch.Available)
        {
            DateTimeOffset createdAt = timeProvider.GetUtcNow();
            for (int index = 0; index < chunks.Count; index++)
            {
                dbContext.KnowledgeEmbeddings.Add(KnowledgeEmbedding.Create(
                    chunks[index].Id,
                    batch.Model!,
                    batch.Vectors[index],
                    createdAt));
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return IngestionStageOutcome.Worked;
    }

    private async Task<KnowledgeEmbeddingBatch> GenerateEmbeddingsAsync(
        IReadOnlyList<string> contents,
        CancellationToken cancellationToken)
    {
        List<ReadOnlyMemory<float>> vectors = [];
        string? model = null;

        foreach (string[] batch in contents.Chunk(EmbeddingBatchSize))
        {
            KnowledgeEmbeddingBatch result = await embeddingService.GenerateAsync(
                batch,
                cancellationToken);
            if (!result.Available)
            {
                return result;
            }

            model ??= result.Model;
            vectors.AddRange(result.Vectors);
        }

        return new KnowledgeEmbeddingBatch(true, model, vectors);
    }
}
