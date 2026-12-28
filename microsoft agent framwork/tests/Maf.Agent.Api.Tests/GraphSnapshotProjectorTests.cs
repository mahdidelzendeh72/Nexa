using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.Tests;

public sealed class GraphSnapshotProjectorTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public void Maps_active_nodes_with_their_community_and_type()
    {
        GraphNode a = Node("United States", NodeType.Document);
        GraphNode b = Node("Treaty", NodeType.Concept);
        GraphCommunity community = Community(a.Id);

        GraphSnapshot snapshot = GraphSnapshotProjector.Project([a, b], [], [community]);

        GraphNodeView viewA = snapshot.Nodes.Single(node => node.Id == a.Id);
        GraphNodeView viewB = snapshot.Nodes.Single(node => node.Id == b.Id);
        Assert.Equal("United States", viewA.Label);
        Assert.Equal("document", viewA.Type);
        Assert.Equal(nameof(ConfidenceLabel.Extracted), viewA.Confidence);
        Assert.Equal(community.Id, viewA.CommunityId);
        Assert.Null(viewB.CommunityId);
    }

    [Fact]
    public void Keeps_only_edges_between_active_nodes()
    {
        GraphNode a = Node("A", NodeType.Document);
        GraphNode b = Node("B", NodeType.Document);
        Guid mergedAway = Guid.NewGuid();

        GraphEdge kept = Edge(a.Id, b.Id);
        GraphEdge dangling = Edge(a.Id, mergedAway);

        GraphSnapshot snapshot =
            GraphSnapshotProjector.Project([a, b], [kept, dangling], []);

        GraphEdgeView edge = Assert.Single(snapshot.Edges);
        Assert.Equal(kept.Id, edge.Id);
        Assert.Equal(a.Id, edge.Source);
        Assert.Equal(b.Id, edge.Target);
    }

    [Fact]
    public void Reports_community_title_and_member_count()
    {
        GraphNode a = Node("A", NodeType.Document);
        GraphNode b = Node("B", NodeType.Document);
        GraphCommunity community = Community(a.Id, b.Id);
        community.SetReport(
            CommunityReport.Create("Contracts", "A summary.", "qwen", 42, Now),
            Now);

        GraphSnapshot snapshot =
            GraphSnapshotProjector.Project([a, b], [], [community]);

        GraphCommunityView view = Assert.Single(snapshot.Communities);
        Assert.Equal("Contracts", view.Title);
        Assert.Equal(2, view.MemberCount);
    }

    [Fact]
    public void Community_without_a_report_has_a_null_title()
    {
        GraphNode a = Node("A", NodeType.Document);
        GraphCommunity community = Community(a.Id);

        GraphSnapshot snapshot = GraphSnapshotProjector.Project([a], [], [community]);

        Assert.Null(Assert.Single(snapshot.Communities).Title);
    }

    private static GraphNode Node(string label, NodeType type) =>
        GraphNode.Create(Guid.NewGuid(), label, type, ConfidenceLabel.Extracted, Now);

    private static GraphEdge Edge(Guid source, Guid target) =>
        GraphEdge.Create(
            Guid.NewGuid(),
            source,
            target,
            RelationType.References,
            1d,
            ConfidenceLabel.Extracted,
            Now);

    private static GraphCommunity Community(params Guid[] memberIds)
    {
        GraphCommunity community = GraphCommunity.Create(Guid.NewGuid(), Now);
        foreach (Guid memberId in memberIds)
        {
            community.AddMember(memberId, Now);
        }

        return community;
    }
}
