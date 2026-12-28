using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// گره/یال/جامعه و provenanceِ آن‌ها را به DTOهای جزئیات تبدیل می‌کند. منطقِ خالص و
/// بدونِ دیتابیس تا قابلِ‌تست باشد؛ endpoint موجودیت‌ها و لینک‌ها را از Postgres می‌خواند و
/// این متدها را صدا می‌زند. نگاشتِ <paramref name="documentNames"/> برای نمایشِ نامِ سند
/// در شاهدها به‌کار می‌رود (ممکن است سند نداشته باشیم ⇒ نام <c>null</c>).
/// </summary>
public static class GraphDetailProjector
{
    public static GraphNodeDetailView ProjectNode(
        GraphNode node,
        IReadOnlyList<GraphSourceLink> links,
        IReadOnlyDictionary<Guid, string> documentNames)
    {
        ArgumentNullException.ThrowIfNull(node);

        return new GraphNodeDetailView(
            node.Id,
            node.Label,
            node.Type.Value,
            node.Confidence.ToString(),
            [.. node.Aliases],
            BuildEvidence(links, documentNames));
    }

    public static GraphEdgeDetailView ProjectEdge(
        GraphEdge edge,
        string? sourceLabel,
        string? targetLabel,
        IReadOnlyList<GraphSourceLink> links,
        IReadOnlyDictionary<Guid, string> documentNames)
    {
        ArgumentNullException.ThrowIfNull(edge);

        return new GraphEdgeDetailView(
            edge.Id,
            edge.SourceNodeId,
            edge.TargetNodeId,
            sourceLabel,
            targetLabel,
            edge.Type.Value,
            edge.Weight,
            edge.Confidence.ToString(),
            BuildEvidence(links, documentNames));
    }

    public static GraphCommunityDetailView ProjectCommunity(
        GraphCommunity community,
        IReadOnlyList<GraphNode> members)
    {
        ArgumentNullException.ThrowIfNull(community);
        ArgumentNullException.ThrowIfNull(members);

        CommunityReport? report = community.Report;
        List<GraphCommunityMemberView> memberViews =
        [
            .. members
                .OrderBy(member => member.Label, StringComparer.OrdinalIgnoreCase)
                .Select(member => new GraphCommunityMemberView(
                    member.Id,
                    member.Label,
                    member.Type.Value)),
        ];

        return new GraphCommunityDetailView(
            community.Id,
            report?.Title,
            report?.Summary,
            report?.Model,
            report?.TokenUsage,
            report?.GeneratedAt,
            memberViews);
    }

    private static IReadOnlyList<SourceEvidenceView> BuildEvidence(
        IReadOnlyList<GraphSourceLink> links,
        IReadOnlyDictionary<Guid, string> documentNames)
    {
        ArgumentNullException.ThrowIfNull(links);
        ArgumentNullException.ThrowIfNull(documentNames);

        return
        [
            .. links.Select(link => new SourceEvidenceView(
                link.DocumentId,
                documentNames.TryGetValue(link.DocumentId, out string? name) ? name : null,
                link.ChunkId,
                link.SourceType,
                link.Snippet,
                link.Strength)),
        ];
    }
}
