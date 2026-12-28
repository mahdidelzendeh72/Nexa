using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// گره‌ها/یال‌ها/جامعه‌های دامنه را به یک <see cref="GraphSnapshot"/> تخت تبدیل می‌کند.
/// منطقِ خالص و بدونِ وابستگی به دیتابیس تا قابلِ‌تست باشد: endpoint فقط لیست‌ها را از
/// Postgres می‌خواند و این متد را صدا می‌زند.
/// <list type="bullet">
/// <item>فقط یال‌هایی نگه داشته می‌شوند که هر دو سرشان در مجموعهٔ گره‌های فعال باشند.</item>
/// <item>نگاشتِ گره→جامعه از <see cref="GraphCommunity.MemberNodeIds"/> (منبعِ حقیقت در
/// Postgres) ساخته می‌شود؛ هر گره حداکثر به یک جامعه نسبت داده می‌شود.</item>
/// </list>
/// </summary>
public static class GraphSnapshotProjector
{
    public static GraphSnapshot Project(
        IReadOnlyList<GraphNode> activeNodes,
        IReadOnlyList<GraphEdge> edges,
        IReadOnlyList<GraphCommunity> communities)
    {
        ArgumentNullException.ThrowIfNull(activeNodes);
        ArgumentNullException.ThrowIfNull(edges);
        ArgumentNullException.ThrowIfNull(communities);

        HashSet<Guid> activeIds = [.. activeNodes.Select(node => node.Id)];

        Dictionary<Guid, Guid> nodeToCommunity = [];
        foreach (GraphCommunity community in communities)
        {
            foreach (Guid memberId in community.MemberNodeIds)
            {
                nodeToCommunity.TryAdd(memberId, community.Id);
            }
        }

        List<GraphNodeView> nodeViews =
        [
            .. activeNodes.Select(node => new GraphNodeView(
                node.Id,
                node.Label,
                node.Type.Value,
                node.Confidence.ToString(),
                nodeToCommunity.TryGetValue(node.Id, out Guid communityId)
                    ? communityId
                    : null)),
        ];

        List<GraphEdgeView> edgeViews =
        [
            .. edges
                .Where(edge =>
                    activeIds.Contains(edge.SourceNodeId)
                    && activeIds.Contains(edge.TargetNodeId))
                .Select(edge => new GraphEdgeView(
                    edge.Id,
                    edge.SourceNodeId,
                    edge.TargetNodeId,
                    edge.Type.Value,
                    edge.Weight,
                    edge.Confidence.ToString())),
        ];

        List<GraphCommunityView> communityViews =
        [
            .. communities.Select(community => new GraphCommunityView(
                community.Id,
                community.Report?.Title,
                community.MemberNodeIds.Count)),
        ];

        return new GraphSnapshot(nodeViews, edgeViews, communityViews);
    }
}
