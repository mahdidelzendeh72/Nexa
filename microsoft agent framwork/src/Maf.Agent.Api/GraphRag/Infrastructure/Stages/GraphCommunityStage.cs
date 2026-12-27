using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.Ingestion.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Maf.Agent.Api.GraphRag.Infrastructure.Stages;

/// <summary>
/// مرحلهٔ تشخیصِ جامعه در پایپلاینِ ingestion (بعد از dedup): گرافِ فعال (گره‌های غیرِ
/// merged و یال‌های بینشان) را از Postgres می‌خواند، با <see cref="ICommunityDetector"/>
/// خوشه‌بندی می‌کند، با <see cref="IGraphCommunityReconciler"/> خوشه‌ها را به جامعه‌های
/// موجود تطبیق می‌دهد (حفظِ شناسه) و برای جامعه‌های نو/تغییرکرده با
/// <see cref="IGraphCommunityReportService"/> گزارش می‌سازد. فقط وقتی گراف در این ingestion
/// تغییر کرده باشد (markerِ <see cref="GraphExtractionPerformed"/>) اجرا می‌شود.
/// </summary>
internal sealed class GraphCommunityStage(
    ApplicationDbContext dbContext,
    ICommunityDetector detector,
    IGraphCommunityReconciler reconciler,
    IGraphCommunityReportService reportService,
    IOptions<GraphCommunityOptions> options,
    ILogger<GraphCommunityStage> logger)
    : IIngestionStage
{
    private readonly GraphCommunityOptions _options = options.Value;

    public int Order => IngestionStageOrder.GraphCommunity;

    public async Task<IngestionStageOutcome> ExecuteAsync(
        IngestionContext context,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled || context.Get<GraphExtractionPerformed>() is null)
        {
            return IngestionStageOutcome.Skipped;
        }

        List<Guid> nodeIds = await dbContext.GraphNodes
            .Where(node => node.MergedIntoId == null)
            .Select(node => node.Id)
            .ToListAsync(cancellationToken);
        if (nodeIds.Count == 0)
        {
            return IngestionStageOutcome.Skipped;
        }

        var rawEdges = await dbContext.GraphEdges
            .Where(edge =>
                nodeIds.Contains(edge.SourceNodeId) &&
                nodeIds.Contains(edge.TargetNodeId))
            .Select(edge => new
            {
                edge.SourceNodeId,
                edge.TargetNodeId,
                edge.Weight,
            })
            .ToListAsync(cancellationToken);
        List<CommunityDetectionEdge> edges =
        [
            .. rawEdges.Select(edge => new CommunityDetectionEdge(
                edge.SourceNodeId,
                edge.TargetNodeId,
                edge.Weight)),
        ];

        IReadOnlyList<IReadOnlyList<Guid>> clusters =
            detector.Detect(new CommunityDetectionGraph(nodeIds, edges));

        GraphCommunityReconciliationResult result =
            await reconciler.ReconcileAsync(clusters, cancellationToken);
        await reportService.GenerateAsync(result.ReportTargets, cancellationToken);

        if (result.Created == 0 && result.Updated == 0 && result.Removed == 0)
        {
            return IngestionStageOutcome.Skipped;
        }

        logger.LogInformation(
            "Community detection for document {DocumentId}: {Created} new, {Updated} updated, " +
            "{Removed} removed, {Reports} report(s) generated.",
            context.DocumentId,
            result.Created,
            result.Updated,
            result.Removed,
            result.ReportTargets.Count);
        return IngestionStageOutcome.Worked;
    }
}
