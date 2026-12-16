using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.GraphRag.Infrastructure;

namespace Maf.Agent.Api.Tests;

public sealed class GraphSyncPayloadSerializerTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Node_payload_round_trips_full_state()
    {
        GraphNode canonical = GraphNode.Create(
            Guid.NewGuid(),
            "Graph RAG",
            NodeType.Concept,
            ConfidenceLabel.Inferred,
            Now);
        GraphNode duplicate = GraphNode.Create(
            Guid.NewGuid(),
            "GraphRAG",
            NodeType.Concept,
            ConfidenceLabel.Extracted,
            Now);
        canonical.Absorb(duplicate, Now);

        GraphNodeSnapshot snapshot = GraphSyncPayloadSerializer.DeserializeNode(
            GraphSyncPayloadSerializer.Serialize(canonical));

        Assert.Equal(canonical.Id, snapshot.Id);
        Assert.Equal("Graph RAG", snapshot.Label);
        Assert.Equal("concept", snapshot.Type);
        Assert.Equal(nameof(ConfidenceLabel.Extracted), snapshot.Confidence);
        Assert.Null(snapshot.MergedIntoId);
        Assert.Contains("GraphRAG", snapshot.Aliases);
        Assert.Equal(canonical.Version, snapshot.Version);
    }

    [Fact]
    public void Edge_payload_round_trips_full_state()
    {
        GraphEdge edge = GraphEdge.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            RelationType.References,
            1.5,
            ConfidenceLabel.Extracted,
            Now);

        GraphEdgeSnapshot snapshot = GraphSyncPayloadSerializer.DeserializeEdge(
            GraphSyncPayloadSerializer.Serialize(edge));

        Assert.Equal(edge.Id, snapshot.Id);
        Assert.Equal(edge.SourceNodeId, snapshot.SourceNodeId);
        Assert.Equal(edge.TargetNodeId, snapshot.TargetNodeId);
        Assert.Equal("references", snapshot.Type);
        Assert.Equal(1.5, snapshot.Weight);
        Assert.Equal(1, snapshot.Version);
    }

    [Fact]
    public void Community_payload_round_trips_report_and_members()
    {
        GraphCommunity community = GraphCommunity.Create(Guid.NewGuid(), Now);
        Guid member = Guid.NewGuid();
        community.AddMember(member, Now);
        community.SetReport(
            CommunityReport.Create("Title", "Summary", "qwen3", 128, Now),
            Now);

        GraphCommunitySnapshot snapshot = GraphSyncPayloadSerializer.DeserializeCommunity(
            GraphSyncPayloadSerializer.Serialize(community));

        Assert.Equal(community.Id, snapshot.Id);
        Assert.Contains(member, snapshot.MemberNodeIds);
        Assert.NotNull(snapshot.Report);
        Assert.Equal("Title", snapshot.Report!.Title);
        Assert.Equal(128, snapshot.Report.TokenUsage);
        Assert.Equal(community.Version, snapshot.Version);
    }
}
