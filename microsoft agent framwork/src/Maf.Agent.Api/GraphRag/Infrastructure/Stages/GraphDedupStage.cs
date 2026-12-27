using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.Ingestion.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Maf.Agent.Api.GraphRag.Infrastructure.Stages;

/// <summary>
/// مرحلهٔ dedup در پایپلاینِ ingestion (بعد از استخراجِ گراف): فقط گره‌هایی را که همین
/// سند لمس کرده کاندید می‌گیرد، با <see cref="IGraphDuplicateCandidateSource"/> مشابه‌های
/// هم‌نوع را می‌یابد، با <see cref="IGraphDuplicateAdjudicator"/> (LLM) تأیید می‌گیرد و در
/// صورتِ تأیید با <see cref="IGraphNodeMerger"/> ادغام می‌کند. precision-first: فقط با
/// تأییدِ صریح ادغام می‌شود. اگر استخراجِ تازه‌ای رخ نداده باشد (سندِ بدونِ‌تغییر) اجرا نمی‌شود.
/// </summary>
internal sealed class GraphDedupStage(
    ApplicationDbContext dbContext,
    IGraphWriteRepository repository,
    IGraphDuplicateCandidateSource candidateSource,
    IGraphDuplicateAdjudicator adjudicator,
    IGraphNodeMerger merger,
    IOptions<GraphDedupOptions> options,
    ILogger<GraphDedupStage> logger)
    : IIngestionStage
{
    private readonly GraphDedupOptions _options = options.Value;

    public int Order => IngestionStageOrder.GraphResolve;

    public async Task<IngestionStageOutcome> ExecuteAsync(
        IngestionContext context,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled || context.Get<GraphExtractionPerformed>() is null)
        {
            return IngestionStageOutcome.Skipped;
        }

        Guid documentId = context.DocumentId;
        List<Guid> nodeIds = await dbContext.GraphSourceLinks
            .Where(link =>
                link.DocumentId == documentId &&
                link.EntityKind == GraphEntityKind.Node)
            .Select(link => link.EntityId)
            .Distinct()
            .ToListAsync(cancellationToken);
        if (nodeIds.Count == 0)
        {
            return IngestionStageOutcome.Skipped;
        }

        int merges = 0;
        foreach (Guid nodeId in nodeIds)
        {
            merges += await DedupNodeAsync(nodeId, cancellationToken);
        }

        if (merges == 0)
        {
            return IngestionStageOutcome.Skipped;
        }

        logger.LogInformation(
            "Dedup merged {Merges} duplicate node(s) for document {DocumentId}.",
            merges,
            documentId);
        return IngestionStageOutcome.Worked;
    }

    private async Task<int> DedupNodeAsync(Guid nodeId, CancellationToken cancellationToken)
    {
        GraphNode? node = await repository.FindNodeAsync(nodeId, cancellationToken);
        if (node is null || node.IsMerged)
        {
            return 0;
        }

        IReadOnlyList<GraphNode> candidates =
            await candidateSource.FindCandidatesAsync(node, cancellationToken);

        int merges = 0;
        foreach (GraphNode candidate in candidates)
        {
            if (candidate.IsMerged)
            {
                continue;
            }

            if (!await adjudicator.AreSameEntityAsync(node, candidate, cancellationToken))
            {
                continue;
            }

            int nodeDependents =
                await repository.CountNodesMergedIntoAsync(node.Id, cancellationToken);
            int candidateDependents =
                await repository.CountNodesMergedIntoAsync(candidate.Id, cancellationToken);
            int nodeProvenance = await CountNodeProvenanceAsync(node.Id, cancellationToken);
            int candidateProvenance =
                await CountNodeProvenanceAsync(candidate.Id, cancellationToken);
            (GraphNode canonical, GraphNode duplicate) = GraphCanonicalSelector.Select(
                node,
                nodeDependents,
                nodeProvenance,
                candidate,
                candidateDependents,
                candidateProvenance);

            await merger.MergeAsync(canonical.Id, duplicate.Id, cancellationToken);
            merges++;

            // اگر خودِ این گره به‌عنوان تکراری ادغام شد، پردازشِ ادامه‌اش بی‌معناست.
            if (duplicate.Id == node.Id)
            {
                break;
            }
        }

        return merges;
    }

    private async Task<int> CountNodeProvenanceAsync(
        Guid nodeId,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<GraphSourceLink> links = await repository.GetSourceLinksByEntityAsync(
            GraphEntityKind.Node,
            nodeId,
            cancellationToken);
        return links.Count;
    }
}
