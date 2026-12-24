using Maf.Agent.Api.Data;
using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Knowledge.Application;
using Maf.Agent.Api.Knowledge.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>
/// بخش‌های استخراج‌شده را به chunk می‌شکند و همان‌جا در DB می‌نویسد. اگر chunkهای سند
/// از قبل موجود باشند (resume)، به‌جای تولیدِ دوباره آن‌ها را از DB بازسازی می‌کند.
/// </summary>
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

        Guid documentId = context.DocumentId;
        state.Attempt.BeginChunking();

        bool chunksExist = await dbContext.KnowledgeChunks
            .AnyAsync(chunk => chunk.DocumentId == documentId, cancellationToken);
        if (chunksExist)
        {
            List<KnowledgeChunk> existing = await dbContext.KnowledgeChunks
                .Where(chunk => chunk.DocumentId == documentId)
                .OrderBy(chunk => chunk.Ordinal)
                .ToListAsync(cancellationToken);
            context.Set(new PersistedChunkSet(existing));
            await dbContext.SaveChangesAsync(cancellationToken);
            return IngestionStageOutcome.Skipped;
        }

        IReadOnlyList<ExtractedSection> sections =
            context.Require<ExtractedSectionSet>().Sections;
        IReadOnlyList<KnowledgeChunkDraft> drafts = chunker.CreateChunks(sections);
        if (drafts.Count == 0)
        {
            throw new InvalidOperationException(
                "No searchable text could be extracted from the document.");
        }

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

        context.Set(new PersistedChunkSet(chunks));
        return IngestionStageOutcome.Worked;
    }
}
