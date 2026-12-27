using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.GraphRag.Infrastructure;

namespace Maf.Agent.Api.Tests;

public sealed class GraphExtractionPersisterTests
{
    private static readonly Guid Document = Guid.NewGuid();

    [Fact]
    public async Task Persists_entities_relationships_and_provenance()
    {
        FakeWriteRepository repository = new();
        GraphExtractionPersister persister = new(repository, TimeProvider.System);

        await persister.PersistChunkAsync(
            Document,
            1,
            "hash1",
            new GraphExtractionResult(
                [
                    new ExtractedEntity("Alice", "person", "an author"),
                    new ExtractedEntity("Graph", "concept", "a structure"),
                ],
                [
                    new ExtractedRelationship("Alice", "Graph", "defines", "defines it", 8),
                ],
                0),
            CancellationToken.None);

        Assert.Equal(2, persister.NodeCount);
        Assert.Equal(1, persister.EdgeCount);
        Assert.Equal(2, repository.AddedNodes.Count);
        GraphEdge edge = Assert.Single(repository.AddedEdges);
        Assert.Equal(8, edge.Weight);
        Assert.Equal(ConfidenceLabel.Extracted, edge.Confidence);
        // سه لینکِ منشأ: دو گره + یک یال.
        Assert.Equal(3, repository.SourceLinks.Count);
        Assert.All(repository.SourceLinks, link => Assert.Equal(1, link.ChunkId));
    }

    [Fact]
    public async Task Reuses_nodes_case_insensitively_across_chunks()
    {
        FakeWriteRepository repository = new();
        GraphExtractionPersister persister = new(repository, TimeProvider.System);

        await persister.PersistChunkAsync(
            Document,
            1,
            "h1",
            new GraphExtractionResult(
                [new ExtractedEntity("Alice", "person", "a")],
                [],
                0),
            CancellationToken.None);
        await persister.PersistChunkAsync(
            Document,
            2,
            "h2",
            new GraphExtractionResult(
                [new ExtractedEntity("alice", "Person", "a")],
                [],
                0),
            CancellationToken.None);

        Assert.Equal(1, persister.NodeCount);
        Assert.Single(repository.AddedNodes);
    }

    [Fact]
    public async Task Sums_edge_weight_when_relationship_recurs()
    {
        FakeWriteRepository repository = new();
        GraphExtractionPersister persister = new(repository, TimeProvider.System);

        GraphExtractionResult Make(double strength) =>
            new(
                [
                    new ExtractedEntity("Alice", "person", "a"),
                    new ExtractedEntity("Graph", "concept", "b"),
                ],
                [new ExtractedRelationship("Alice", "Graph", "defines", "x", strength)],
                0);

        await persister.PersistChunkAsync(Document, 1, "h1", Make(8), CancellationToken.None);
        await persister.PersistChunkAsync(Document, 2, "h2", Make(6), CancellationToken.None);

        Assert.Equal(1, persister.EdgeCount);
        GraphEdge edge = Assert.Single(repository.AddedEdges);
        Assert.Equal(14, edge.Weight);
    }

    [Fact]
    public async Task Skips_relationship_with_unknown_endpoint()
    {
        FakeWriteRepository repository = new();
        GraphExtractionPersister persister = new(repository, TimeProvider.System);

        await persister.PersistChunkAsync(
            Document,
            1,
            "h1",
            new GraphExtractionResult(
                [new ExtractedEntity("Alice", "person", "a")],
                [new ExtractedRelationship("Alice", "Ghost", "knows", "x", 5)],
                0),
            CancellationToken.None);

        Assert.Equal(0, persister.EdgeCount);
        Assert.Empty(repository.AddedEdges);
    }

    [Fact]
    public async Task Upserts_against_a_preexisting_node_from_the_store()
    {
        FakeWriteRepository repository = new();
        GraphNode stored = GraphNode.Create(
            Guid.NewGuid(),
            "Alice",
            NodeType.From("person"),
            ConfidenceLabel.Extracted,
            DateTimeOffset.UtcNow);
        repository.Seed(stored);
        GraphExtractionPersister persister = new(repository, TimeProvider.System);

        await persister.PersistChunkAsync(
            Document,
            1,
            "h1",
            new GraphExtractionResult(
                [new ExtractedEntity("alice", "person", "a")],
                [],
                0),
            CancellationToken.None);

        Assert.Empty(repository.AddedNodes);
        Assert.Equal(1, persister.NodeCount);
    }

    private sealed class FakeWriteRepository : IGraphWriteRepository
    {
        private readonly List<GraphNode> _store = [];

        public List<GraphNode> AddedNodes { get; } = [];
        public List<GraphEdge> AddedEdges { get; } = [];
        public List<GraphSourceLink> SourceLinks { get; } = [];

        public void Seed(GraphNode node) => _store.Add(node);

        public Task<GraphNode?> FindNodeByNaturalKeyAsync(
            string label,
            NodeType type,
            CancellationToken cancellationToken) =>
            Task.FromResult(_store.FirstOrDefault(node =>
                node.Type == type &&
                string.Equals(node.Label, label.Trim(), StringComparison.OrdinalIgnoreCase)));

        public Task<GraphEdge?> FindEdgeByEndpointsAsync(
            Guid sourceNodeId,
            Guid targetNodeId,
            RelationType type,
            CancellationToken cancellationToken) =>
            Task.FromResult(AddedEdges.FirstOrDefault(edge =>
                edge.SourceNodeId == sourceNodeId &&
                edge.TargetNodeId == targetNodeId &&
                edge.Type == type));

        public void AddNode(GraphNode node)
        {
            AddedNodes.Add(node);
            _store.Add(node);
        }

        public void AddEdge(GraphEdge edge) => AddedEdges.Add(edge);

        public void AddSourceLink(GraphSourceLink link) => SourceLinks.Add(link);

        public Task<IReadOnlyList<GraphSourceLink>> GetSourceLinksByDocumentAsync(
            Guid documentId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GraphSourceLink>>(
                [.. SourceLinks.Where(link => link.DocumentId == documentId)]);

        public Task<int> CountOtherDocumentSourceLinksAsync(
            GraphEntityKind entityKind,
            Guid entityId,
            Guid documentId,
            CancellationToken cancellationToken) =>
            Task.FromResult(SourceLinks.Count(link =>
                link.EntityKind == entityKind &&
                link.EntityId == entityId &&
                link.DocumentId != documentId));

        public Task<IReadOnlyList<GraphSourceLink>> GetSourceLinksByEntityAsync(
            GraphEntityKind entityKind,
            Guid entityId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GraphSourceLink>>(
                [.. SourceLinks.Where(link =>
                    link.EntityKind == entityKind && link.EntityId == entityId)]);

        public Task<IReadOnlyList<GraphEdge>> GetIncidentEdgesAsync(
            Guid nodeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GraphEdge>>(
                [.. AddedEdges.Where(edge =>
                    edge.SourceNodeId == nodeId || edge.TargetNodeId == nodeId)]);

        public Task<int> CountNodesMergedIntoAsync(
            Guid canonicalId,
            CancellationToken cancellationToken) =>
            Task.FromResult(_store.Count(node => node.MergedIntoId == canonicalId));

        public Task<IReadOnlyList<GraphNode>> GetNodesMergedIntoAsync(
            Guid canonicalId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GraphNode>>(
                [.. _store.Where(node => node.MergedIntoId == canonicalId)]);

        public void RemoveSourceLink(GraphSourceLink link) => SourceLinks.Remove(link);

        public void UpdateEdge(GraphEdge edge)
        {
        }

        public void UpdateNode(GraphNode node)
        {
        }

        public void RemoveNode(GraphNode node)
        {
        }

        public void ProjectNodeDeletion(GraphNode node)
        {
        }

        public void RemoveEdge(GraphEdge edge)
        {
        }

        public Task<GraphNode?> FindNodeAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(_store.FirstOrDefault(node => node.Id == id));

        public Task<GraphEdge?> FindEdgeAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(AddedEdges.FirstOrDefault(edge => edge.Id == id));

        public Task<GraphCommunity?> FindCommunityAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            Task.FromResult<GraphCommunity?>(null);

        public Task<IReadOnlyList<GraphCommunity>> GetCommunitiesAsync(
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GraphCommunity>>([]);

        public void AddCommunity(GraphCommunity community)
        {
        }

        public void UpdateCommunity(GraphCommunity community)
        {
        }

        public void RemoveCommunity(GraphCommunity community)
        {
        }
    }
}
