using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.Tests;

public sealed class GraphDetailProjectorTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public void Node_detail_exposes_aliases_from_absorbed_duplicates()
    {
        GraphNode canonical = Node("United States");
        GraphNode duplicate = Node("USA");
        canonical.Absorb(duplicate, Now);

        GraphNodeDetailView view = GraphDetailProjector.ProjectNode(
            canonical,
            [],
            new Dictionary<Guid, string>());

        Assert.Equal("United States", view.Label);
        Assert.Contains("USA", view.Aliases);
    }

    [Fact]
    public void Node_detail_builds_evidence_and_resolves_document_names()
    {
        GraphNode node = Node("Treaty");
        Guid knownDocument = Guid.NewGuid();
        Guid unknownDocument = Guid.NewGuid();
        GraphSourceLink known = GraphSourceLink.ForNode(
            node.Id, knownDocument, 12, "file", "hash1", "…evidence one…", Now);
        GraphSourceLink unknown = GraphSourceLink.ForNode(
            node.Id, unknownDocument, 3, "website", "hash2", null, Now);

        GraphNodeDetailView view = GraphDetailProjector.ProjectNode(
            node,
            [known, unknown],
            new Dictionary<Guid, string> { [knownDocument] = "contract.pdf" });

        Assert.Equal(2, view.Evidence.Count);
        SourceEvidenceView first = view.Evidence[0];
        Assert.Equal("contract.pdf", first.DocumentName);
        Assert.Equal(12, first.ChunkId);
        Assert.Equal("file", first.SourceType);
        Assert.Equal("…evidence one…", first.Snippet);
        Assert.Null(view.Evidence[1].DocumentName);
    }

    [Fact]
    public void Edge_detail_resolves_endpoint_labels_and_evidence_strength()
    {
        GraphEdge edge = GraphEdge.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            RelationType.References,
            0.75,
            ConfidenceLabel.Inferred,
            Now);
        Guid document = Guid.NewGuid();
        GraphSourceLink link = GraphSourceLink.ForEdge(
            edge.Id, document, 7, "file", "hash", "…relates to…", 0.4, Now);

        GraphEdgeDetailView view = GraphDetailProjector.ProjectEdge(
            edge,
            "Party",
            "Invoice",
            [link],
            new Dictionary<Guid, string> { [document] = "contract.pdf" });

        Assert.Equal("Party", view.SourceLabel);
        Assert.Equal("Invoice", view.TargetLabel);
        Assert.Equal("references", view.Type);
        Assert.Equal(0.75, view.Weight);
        Assert.Equal(nameof(ConfidenceLabel.Inferred), view.Confidence);
        Assert.Equal(0.4, Assert.Single(view.Evidence).Strength);
    }

    [Fact]
    public void Community_detail_includes_report_and_members_sorted_by_label()
    {
        GraphNode zebra = Node("Zebra");
        GraphNode apple = Node("Apple");
        GraphCommunity community = GraphCommunity.Create(Guid.NewGuid(), Now);
        community.AddMember(zebra.Id, Now);
        community.AddMember(apple.Id, Now);
        community.SetReport(
            CommunityReport.Create("Contracts", "A summary.", "qwen", 42, Now),
            Now);

        GraphCommunityDetailView view =
            GraphDetailProjector.ProjectCommunity(community, [zebra, apple]);

        Assert.Equal("Contracts", view.Title);
        Assert.Equal("A summary.", view.Summary);
        Assert.Equal("qwen", view.Model);
        Assert.Equal(42, view.TokenUsage);
        Assert.Equal(["Apple", "Zebra"], view.Members.Select(member => member.Label));
    }

    [Fact]
    public void Community_detail_without_a_report_has_null_report_fields()
    {
        GraphCommunity community = GraphCommunity.Create(Guid.NewGuid(), Now);

        GraphCommunityDetailView view =
            GraphDetailProjector.ProjectCommunity(community, []);

        Assert.Null(view.Title);
        Assert.Null(view.Summary);
        Assert.Null(view.Model);
        Assert.Null(view.TokenUsage);
        Assert.Null(view.GeneratedAt);
        Assert.Empty(view.Members);
    }

    private static GraphNode Node(string label) =>
        GraphNode.Create(
            Guid.NewGuid(),
            label,
            NodeType.Document,
            ConfidenceLabel.Extracted,
            Now);
}
