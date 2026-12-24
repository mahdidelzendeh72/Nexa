using Maf.Agent.Api.Data;
using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Knowledge.Application;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>برای chunkها embedding تولید می‌کند (در نبودِ سرویس، best-effort و اختیاری).</summary>
internal sealed class EmbedStage(
    ApplicationDbContext dbContext,
    IKnowledgeEmbeddingService embeddingService)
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

        IReadOnlyList<KnowledgeChunkDraft> drafts =
            context.Require<KnowledgeChunkDraftSet>().Drafts;

        state.Attempt.BeginEmbedding();
        await dbContext.SaveChangesAsync(cancellationToken);

        KnowledgeEmbeddingBatch batch =
            await GenerateEmbeddingsAsync(drafts, cancellationToken);
        context.Set(new KnowledgeEmbeddingResult(batch));
        return IngestionStageOutcome.Worked;
    }

    private async Task<KnowledgeEmbeddingBatch> GenerateEmbeddingsAsync(
        IReadOnlyList<KnowledgeChunkDraft> chunks,
        CancellationToken cancellationToken)
    {
        List<ReadOnlyMemory<float>> vectors = [];
        string? model = null;

        foreach (KnowledgeChunkDraft[] batch in chunks.Chunk(EmbeddingBatchSize))
        {
            KnowledgeEmbeddingBatch result = await embeddingService.GenerateAsync(
                batch.Select(chunk => chunk.Content).ToArray(),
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
