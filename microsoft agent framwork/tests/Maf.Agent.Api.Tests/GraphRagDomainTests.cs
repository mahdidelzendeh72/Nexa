using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.Tests;

public sealed class GraphRagDomainTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("  Code  ", "code")]
    [InlineData("Conceptually-Related-To", "conceptually-related-to")]
    public void Node_type_is_trimmed_and_lowercased(string input, string expected)
    {
        NodeType type = NodeType.From(input);

        Assert.Equal(expected, type.Value);
    }

    [Fact]
    public void Node_types_with_same_normalized_value_are_equal()
    {
        Assert.Equal(NodeType.From("CODE"), NodeType.Code);
        Assert.True(NodeType.From(" code ") == NodeType.Code);
    }

    [Fact]
    public void Node_type_rejects_blank_values()
    {
        Assert.Throws<ArgumentException>(() => NodeType.From("   "));
    }

    [Fact]
    public void Relation_type_is_open_vocabulary()
    {
        RelationType custom = RelationType.From("Depends-On");

        Assert.Equal("depends-on", custom.Value);
    }

    [Fact]
    public void Node_bumps_version_and_timestamp_on_mutation()
    {
        GraphNode node = CreateNode();

        node.Reassess(ConfidenceLabel.Ambiguous, Now.AddMinutes(1));

        Assert.Equal(ConfidenceLabel.Ambiguous, node.Confidence);
        Assert.Equal(2, node.Version);
        Assert.Equal(Now.AddMinutes(1), node.UpdatedAt);
    }

    [Fact]
    public void Node_mutation_is_a_no_op_when_value_is_unchanged()
    {
        GraphNode node = CreateNode();

        node.Reassess(ConfidenceLabel.Extracted, Now.AddMinutes(1));

        Assert.Equal(1, node.Version);
    }

    [Fact]
    public void Merged_node_is_read_only()
    {
        GraphNode duplicate = CreateNode();
        GraphNode canonical = CreateNode();

        duplicate.MergeInto(canonical, Now.AddMinutes(1));

        Assert.True(duplicate.IsMerged);
        Assert.Equal(canonical.Id, duplicate.MergedIntoId);
        Assert.Throws<InvalidOperationException>(
            () => duplicate.Reassess(ConfidenceLabel.Ambiguous, Now.AddMinutes(2)));
    }

    [Fact]
    public void Canonical_absorbs_alias_and_upgrades_confidence()
    {
        GraphNode canonical = GraphNode.Create(
            Guid.NewGuid(),
            "OpenAI",
            NodeType.Concept,
            ConfidenceLabel.Inferred,
            Now);
        GraphNode duplicate = GraphNode.Create(
            Guid.NewGuid(),
            "Open AI",
            NodeType.Concept,
            ConfidenceLabel.Extracted,
            Now);

        canonical.Absorb(duplicate, Now.AddMinutes(1));

        Assert.Contains("Open AI", canonical.Aliases);
        Assert.Equal(ConfidenceLabel.Extracted, canonical.Confidence);
        Assert.Equal(2, canonical.Version);
    }

    [Fact]
    public void Absorbing_duplicate_label_matching_canonical_is_a_no_op()
    {
        GraphNode canonical = CreateNode();
        GraphNode duplicate = GraphNode.Create(
            Guid.NewGuid(),
            "rich domain",
            NodeType.Concept,
            ConfidenceLabel.Extracted,
            Now);

        canonical.Absorb(duplicate, Now.AddMinutes(1));

        Assert.Empty(canonical.Aliases);
        Assert.Equal(1, canonical.Version);
    }

    [Fact]
    public void Node_cannot_merge_into_itself()
    {
        GraphNode node = CreateNode();

        Assert.Throws<InvalidOperationException>(() => node.MergeInto(node, Now));
    }

    [Fact]
    public void Edge_rejects_self_loops()
    {
        Guid nodeId = Guid.NewGuid();

        Assert.Throws<ArgumentException>(() => GraphEdge.Create(
            Guid.NewGuid(),
            nodeId,
            nodeId,
            RelationType.References,
            weight: 1,
            ConfidenceLabel.Extracted,
            Now));
    }

    [Fact]
    public void Edge_rejects_negative_weight()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GraphEdge.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            RelationType.Calls,
            weight: -0.1,
            ConfidenceLabel.Inferred,
            Now));
    }

    [Fact]
    public void Edge_repoint_rejects_creating_a_self_loop()
    {
        Guid source = Guid.NewGuid();
        Guid target = Guid.NewGuid();
        GraphEdge edge = GraphEdge.Create(
            Guid.NewGuid(),
            source,
            target,
            RelationType.Contains,
            weight: 1,
            ConfidenceLabel.Extracted,
            Now);

        Assert.Throws<InvalidOperationException>(
            () => edge.RepointSource(target, Now.AddMinutes(1)));
    }

    [Fact]
    public void Community_tracks_distinct_members_and_report()
    {
        GraphCommunity community = GraphCommunity.Create(Guid.NewGuid(), Now);
        Guid member = Guid.NewGuid();

        community.AddMember(member, Now.AddMinutes(1));
        community.AddMember(member, Now.AddMinutes(2));
        community.SetReport(
            CommunityReport.Create("Title", "Summary", "bge-m3", tokenUsage: 42, Now),
            Now.AddMinutes(3));

        Assert.Single(community.MemberNodeIds);
        Assert.NotNull(community.Report);
        Assert.Equal(42, community.Report!.TokenUsage);
    }

    [Fact]
    public void Source_link_records_node_provenance()
    {
        Guid nodeId = Guid.NewGuid();
        Guid documentId = Guid.NewGuid();

        GraphSourceLink link = GraphSourceLink.ForNode(
            nodeId,
            documentId,
            chunkId: 7,
            sourceType: "File",
            sourceHash: new string('a', 64),
            snippet: "  evidence  ",
            Now);

        Assert.Equal(GraphEntityKind.Node, link.EntityKind);
        Assert.Equal(nodeId, link.EntityId);
        Assert.Equal(documentId, link.DocumentId);
        Assert.Equal(7, link.ChunkId);
        Assert.Equal("file", link.SourceType);
        Assert.Equal("evidence", link.Snippet);
    }

    [Fact]
    public void Source_link_requires_a_hash_for_change_detection()
    {
        Assert.Throws<ArgumentException>(() => GraphSourceLink.ForEdge(
            Guid.NewGuid(),
            Guid.NewGuid(),
            chunkId: null,
            sourceType: "file",
            sourceHash: "   ",
            snippet: null,
            strength: 1d,
            Now));
    }

    [Fact]
    public void Source_link_rejects_non_positive_chunk_id()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => GraphSourceLink.ForNode(
            Guid.NewGuid(),
            Guid.NewGuid(),
            chunkId: 0,
            sourceType: "file",
            sourceHash: "hash",
            snippet: null,
            Now));
    }

    [Fact]
    public void Outbox_entry_transitions_from_pending_to_synced()
    {
        GraphSyncOutboxEntry entry = GraphSyncOutboxEntry.Enqueue(
            GraphEntityKind.Node,
            Guid.NewGuid(),
            GraphSyncOperation.Insert,
            "{}",
            version: 1,
            Now);

        entry.MarkSynced(Now.AddSeconds(5));

        Assert.Equal(GraphSyncStatus.Synced, entry.Status);
        Assert.Equal(1, entry.AttemptCount);
        Assert.Equal(Now.AddSeconds(5), entry.ProcessedAt);
    }

    [Fact]
    public void Failed_outbox_entry_can_be_rescheduled()
    {
        GraphSyncOutboxEntry entry = GraphSyncOutboxEntry.Enqueue(
            GraphEntityKind.Edge,
            Guid.NewGuid(),
            GraphSyncOperation.Update,
            "{}",
            version: 2,
            Now);

        entry.MarkFailed("neo4j unavailable", Now.AddSeconds(5));
        entry.Reschedule();

        Assert.Equal(GraphSyncStatus.Pending, entry.Status);
        Assert.Null(entry.Error);
        Assert.Equal(1, entry.AttemptCount);
    }

    private static GraphNode CreateNode() =>
        GraphNode.Create(
            Guid.NewGuid(),
            "Rich domain",
            NodeType.Concept,
            ConfidenceLabel.Extracted,
            Now);
}
