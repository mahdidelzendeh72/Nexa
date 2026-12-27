using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.GraphRag.Infrastructure;

namespace Maf.Agent.Api.Tests;

public sealed class GraphDocumentCleanupServiceTests
{
    private static readonly Guid DocumentA = Guid.NewGuid();
    private static readonly Guid DocumentB = Guid.NewGuid();
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public async Task Removes_edge_and_nodes_referenced_only_by_the_document()
    {
        FakeRepository repository = new();
        GraphNode alice = Node("Alice", "person");
        GraphNode graph = Node("Graph", "concept");
        GraphEdge edge = Edge(alice, graph, "defines", 8);
        repository.Seed(alice, graph);
        repository.Seed(edge);
        repository.SeedLink(GraphSourceLink.ForNode(alice.Id, DocumentA, 1, "file", "h", null, Now));
        repository.SeedLink(GraphSourceLink.ForNode(graph.Id, DocumentA, 1, "file", "h", null, Now));
        repository.SeedLink(
            GraphSourceLink.ForEdge(edge.Id, DocumentA, 1, "file", "h", null, 8, Now));

        await Service(repository).CleanupAsync(DocumentA, CancellationToken.None);

        Assert.Contains(edge, repository.RemovedEdges);
        Assert.Contains(alice, repository.RemovedNodes);
        Assert.Contains(graph, repository.RemovedNodes);
        Assert.Empty(repository.Links);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task Keeps_shared_edge_and_subtracts_only_this_documents_strength()
    {
        FakeRepository repository = new();
        GraphNode alice = Node("Alice", "person");
        GraphNode graph = Node("Graph", "concept");
        GraphEdge edge = Edge(alice, graph, "defines", 14);
        repository.Seed(alice, graph);
        repository.Seed(edge);
        // سندِ A سهمِ ۸ و سندِ B سهمِ ۶ به همین یال داده‌اند.
        repository.SeedLink(
            GraphSourceLink.ForEdge(edge.Id, DocumentA, 1, "file", "h", null, 8, Now));
        repository.SeedLink(
            GraphSourceLink.ForEdge(edge.Id, DocumentB, 2, "file", "h", null, 6, Now));
        repository.SeedLink(GraphSourceLink.ForNode(alice.Id, DocumentA, 1, "file", "h", null, Now));
        repository.SeedLink(GraphSourceLink.ForNode(alice.Id, DocumentB, 2, "file", "h", null, Now));

        await Service(repository).CleanupAsync(DocumentA, CancellationToken.None);

        Assert.DoesNotContain(edge, repository.RemovedEdges);
        Assert.Equal(6, edge.Weight);
        Assert.DoesNotContain(alice, repository.RemovedNodes);
        // فقط provenanceهای سندِ A حذف می‌شوند.
        Assert.All(repository.Links, link => Assert.Equal(DocumentB, link.DocumentId));
    }

    [Fact]
    public async Task Keeps_node_still_referenced_by_another_document()
    {
        FakeRepository repository = new();
        GraphNode shared = Node("Shared", "concept");
        repository.Seed(shared);
        repository.SeedLink(GraphSourceLink.ForNode(shared.Id, DocumentA, 1, "file", "h", null, Now));
        repository.SeedLink(GraphSourceLink.ForNode(shared.Id, DocumentB, 2, "file", "h", null, Now));

        await Service(repository).CleanupAsync(DocumentA, CancellationToken.None);

        Assert.DoesNotContain(shared, repository.RemovedNodes);
        GraphSourceLink remaining = Assert.Single(repository.Links);
        Assert.Equal(DocumentB, remaining.DocumentId);
    }

    [Fact]
    public async Task Does_nothing_when_the_document_has_no_links()
    {
        FakeRepository repository = new();

        await Service(repository).CleanupAsync(DocumentA, CancellationToken.None);

        Assert.Equal(0, repository.SaveCount);
    }

    private static GraphDocumentCleanupService Service(FakeRepository repository) =>
        new(repository, repository, TimeProvider.System);

    private static GraphNode Node(string label, string type) =>
        GraphNode.Create(Guid.NewGuid(), label, NodeType.From(type), ConfidenceLabel.Extracted, Now);

    private static GraphEdge Edge(GraphNode source, GraphNode target, string type, double weight) =>
        GraphEdge.Create(
            Guid.NewGuid(),
            source.Id,
            target.Id,
            RelationType.From(type),
            weight,
            ConfidenceLabel.Extracted,
            Now);

    private sealed class FakeRepository : IGraphWriteRepository, IGraphUnitOfWork
    {
        public List<GraphNode> Nodes { get; } = [];
        public List<GraphEdge> Edges { get; } = [];
        public List<GraphSourceLink> Links { get; } = [];
        public List<GraphNode> RemovedNodes { get; } = [];
        public List<GraphEdge> RemovedEdges { get; } = [];
        public int SaveCount { get; private set; }

        public void Seed(params GraphNode[] nodes) => Nodes.AddRange(nodes);

        public void Seed(GraphEdge edge) => Edges.Add(edge);

        public void SeedLink(GraphSourceLink link) => Links.Add(link);

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            SaveCount++;
            return Task.CompletedTask;
        }

        public Task<GraphNode?> FindNodeAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Nodes.FirstOrDefault(node => node.Id == id));

        public Task<GraphEdge?> FindEdgeAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Edges.FirstOrDefault(edge => edge.Id == id));

        public Task<IReadOnlyList<GraphSourceLink>> GetSourceLinksByDocumentAsync(
            Guid documentId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GraphSourceLink>>(
                [.. Links.Where(link => link.DocumentId == documentId)]);

        public Task<int> CountOtherDocumentSourceLinksAsync(
            GraphEntityKind entityKind,
            Guid entityId,
            Guid documentId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Links.Count(link =>
                link.EntityKind == entityKind &&
                link.EntityId == entityId &&
                link.DocumentId != documentId));

        public Task<IReadOnlyList<GraphSourceLink>> GetSourceLinksByEntityAsync(
            GraphEntityKind entityKind,
            Guid entityId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GraphSourceLink>>(
                [.. Links.Where(link =>
                    link.EntityKind == entityKind && link.EntityId == entityId)]);

        public Task<IReadOnlyList<GraphEdge>> GetIncidentEdgesAsync(
            Guid nodeId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GraphEdge>>(
                [.. Edges.Where(edge =>
                    edge.SourceNodeId == nodeId || edge.TargetNodeId == nodeId)]);

        public Task<int> CountNodesMergedIntoAsync(
            Guid canonicalId,
            CancellationToken cancellationToken) =>
            Task.FromResult(Nodes.Count(node => node.MergedIntoId == canonicalId));

        public Task<IReadOnlyList<GraphNode>> GetNodesMergedIntoAsync(
            Guid canonicalId,
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GraphNode>>(
                [.. Nodes.Where(node => node.MergedIntoId == canonicalId)]);

        public void RemoveNode(GraphNode node)
        {
            RemovedNodes.Add(node);
            Nodes.Remove(node);
        }

        public void RemoveEdge(GraphEdge edge)
        {
            RemovedEdges.Add(edge);
            Edges.Remove(edge);
        }

        public void RemoveSourceLink(GraphSourceLink link) => Links.Remove(link);

        public void UpdateEdge(GraphEdge edge)
        {
        }

        public void UpdateNode(GraphNode node)
        {
        }

        public void ProjectNodeDeletion(GraphNode node)
        {
        }

        public void AddNode(GraphNode node) => Nodes.Add(node);

        public void AddEdge(GraphEdge edge) => Edges.Add(edge);

        public void AddSourceLink(GraphSourceLink link) => Links.Add(link);

        public Task<GraphNode?> FindNodeByNaturalKeyAsync(
            string label,
            NodeType type,
            CancellationToken cancellationToken) =>
            Task.FromResult<GraphNode?>(null);

        public Task<GraphEdge?> FindEdgeByEndpointsAsync(
            Guid sourceNodeId,
            Guid targetNodeId,
            RelationType type,
            CancellationToken cancellationToken) =>
            Task.FromResult<GraphEdge?>(null);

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
