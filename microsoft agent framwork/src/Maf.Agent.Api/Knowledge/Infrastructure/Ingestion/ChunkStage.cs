using Maf.Agent.Api.Data;
using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Knowledge.Application;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>بخش‌های استخراج‌شده را به chunkها می‌شکند.</summary>
internal sealed class ChunkStage(
    ApplicationDbContext dbContext,
    IKnowledgeChunker chunker)
    : IIngestionStage
{
    public int Order => IngestionStageOrder.Chunk;

    public async Task<IngestionStageOutcome> ExecuteAsync(
        IngestionContext context,
        CancellationToken cancellationToken)
    {
        KnowledgeIngestionState? state = context.Get<KnowledgeIngestionState>();
        if (state is null)
        {
            return IngestionStageOutcome.Skipped;
        }

        IReadOnlyList<ExtractedSection> sections =
            context.Require<ExtractedSectionSet>().Sections;

        state.Attempt.BeginChunking();
        await dbContext.SaveChangesAsync(cancellationToken);

        IReadOnlyList<KnowledgeChunkDraft> drafts = chunker.CreateChunks(sections);
        if (drafts.Count == 0)
        {
            throw new InvalidOperationException(
                "No searchable text could be extracted from the document.");
        }

        context.Set(new KnowledgeChunkDraftSet(drafts));
        return IngestionStageOutcome.Worked;
    }
}
