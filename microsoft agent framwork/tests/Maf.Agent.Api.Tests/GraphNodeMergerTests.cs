using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.GraphRag.Infrastructure;

namespace Maf.Agent.Api.Tests;

public sealed class GraphNodeMergerTests
{
    private static readonly Guid DocumentA = Guid.NewGuid();
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public async Task Absorbs_duplicate_label_and_marks_it_merged()
    {
        FakeRepository repository = new();
        GraphNode canonical = Node("United States", "place");
        GraphNode duplicate = Node("USA", "place");
        repository.Seed(canonical, duplicate);

        await Merger(repository).MergeAsync(canonical.Id, duplicate.Id, CancellationToken.None);

        Assert.Contains("USA", canonical.Aliases);
        Assert.True(duplicate.IsMerged);
        Assert.Equal(canonical.Id, duplicate.MergedIntoId);
        Assert.Contains(canonical, repository.UpdatedNodes);
        Assert.Equal(1, repository.SaveCount);
    }

    [Fact]
    public async Task Keeps_the_duplicate_in_postgres_but_removes_it_from_the_projection()
    {
        FakeRepository repository = new();
        GraphNode canonical = Node("United States", "place");
        GraphNode duplicate = Node("USA", "place");
        repository.Seed(canonical, duplicate);

        await Merger(repository).MergeAsync(canonical.Id, duplicate.Id, CancellationToken.None);

        // tombstone در Postgres می‌ماند ...
        Assert.Contains(duplicate, repository.Nodes);
        // ... ولی از projectionِ Neo4j حذف می‌شود و Upsertِ مجدد نمی‌خورد.
        Assert.Contains(duplicate, repository.ProjectionDeletedNodes);
        Assert.DoesNotContain(duplicate, repository.UpdatedNodes);
    }

    [Fact]
    public async Task Transfers_node_provenance_to_the_canonical_node()
    {
        FakeRepository repository = new();
        GraphNode canonical = Node("United States", "place");
        GraphNode duplicate = Node("USA", "place");
        repository.Seed(canonical, duplicate);
        repository.SeedLink(
            GraphSourceLink.ForNode(duplicate.Id, DocumentA, 1, "file", "h", null, Now));

        await Merger(repository).MergeAsync(canonical.Id, duplicate.Id, CancellationToken.None);

        GraphSourceLink link = Assert.Single(repository.Links);
        Assert.Equal(canonical.Id, link.EntityId);
    }

    [Fact]
    public async Task Repoints_an_incident_edge_to_the_canonical_node()
    {
        FakeRepository repository = new();
        GraphNode canonical = Node("United States", "place");
        GraphNode duplicate = Node("USA", "place");
        GraphNode city = Node("Austin", "place");
        repository.Seed(canonical, duplicate, city);
        GraphEdge edge = Edge(city, duplicate, "located_in", 4);
        repository.Seed(edge);

        await Merger(repository).MergeAsync(canonical.Id, duplicate.Id, CancellationToken.None);

        Assert.Equal(city.Id, edge.SourceNodeId);
        Assert.Equal(canonical.Id, edge.TargetNodeId);
        Assert.Contains(edge, repository.UpdatedEdges);
    }

    [Fact]
    public async Task Merges_a_parallel_edge_and_sums_the_weight()
    {
        FakeRepository repository = new();
        GraphNode canonical = Node("United States", "place");
        GraphNode duplicate = Node("USA", "place");
        GraphNode city = Node("Austin", "place");
        repository.Seed(canonical, duplicate, city);
        GraphEdge existing = Edge(city, canonical, "located_in", 5);
        GraphEdge parallel = Edge(city, duplicate, "located_in", 3);
        repository.Seed(existing, parallel);
        repository.SeedLink(
            GraphSourceLink.ForEdge(parallel.Id, DocumentA, 1, "file", "h", null, 3, Now));

        await Merger(repository).MergeAsync(canonical.Id, duplicate.Id, CancellationToken.None);

        Assert.Equal(8, existing.Weight);
        Assert.Contains(parallel, repository.RemovedEdges);
        GraphSourceLink link = Assert.Single(repository.Links);
        Assert.Equal(existing.Id, link.EntityId);
    }

    [Fact]
    public async Task Drops_an_edge_that_becomes_a_self_loop()
    {
        FakeRepository repository = new();
        GraphNode canonical = Node("United States", "place");
        GraphNode duplicate = Node("USA", "place");
        repository.Seed(canonical, duplicate);
        GraphEdge edge = Edge(canonical, duplicate, "same_as", 2);
        repository.Seed(edge);
        repository.SeedLink(
            GraphSourceLink.ForEdge(edge.Id, DocumentA, 1, "file", "h", null, 2, Now));

        await Merger(repository).MergeAsync(canonical.Id, duplicate.Id, CancellationToken.None);

        Assert.Contains(edge, repository.RemovedEdges);
        Assert.Empty(repository.Links);
    }

    [Fact]
    public async Task Does_nothing_when_the_duplicate_is_already_merged()
    {
        FakeRepository repository = new();
        GraphNode canonical = Node("United States", "place");
        GraphNode other = Node("The States", "place");
        GraphNode duplicate = Node("USA", "place");
        duplicate.MergeInto(other, Now);
        repository.Seed(canonical, other, duplicate);

        await Merger(repository).MergeAsync(canonical.Id, duplicate.Id, CancellationToken.None);

        Assert.Equal(0, repository.SaveCount);
    }

    [Fact]
    public async Task Flattens_the_chain_so_merge_depth_stays_one()
    {
        // B قبلاً در A ادغام شده (A یک canonicalِ جاافتاده است). حالا A خودش در C ادغام
        // می‌شود؛ باید B مستقیم به C redirect شود تا B→A→C (عمق ۲) رخ ندهد.
        FakeRepository repository = new();
        GraphNode canonical = Node("United States", "place");
        GraphNode established = Node("US", "place");
        GraphNode dependent = Node("U.S.A.", "place");
        dependent.MergeInto(established, Now);
        repository.Seed(canonical, established, dependent);

        await Merger(repository).MergeAsync(canonical.Id, established.Id, CancellationToken.None);

        Assert.Equal(canonical.Id, established.MergedIntoId);
        Assert.Equal(canonical.Id, dependent.MergedIntoId);
        // گرهِ redirect‌شده نباید دوباره در projectionِ Neo4j یا outboxِ گره ظاهر شود.
        Assert.DoesNotContain(dependent, repository.UpdatedNodes);
        Assert.DoesNotContain(dependent, repository.ProjectionDeletedNodes);
    }

    private static GraphNodeMerger Merger(FakeRepository repository) =>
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
        public List<GraphNode> UpdatedNodes { get; } = [];
        public List<GraphNode> ProjectionDeletedNodes { get; } = [];
        public List<GraphEdge> UpdatedEdges { get; } = [];
        public List<GraphEdge> RemovedEdges { get; } = [];
        public int SaveCount { get; private set; }

        public void Seed(params GraphNode[] nodes) => Nodes.AddRange(nodes);

        public void Seed(params GraphEdge[] edges) => Edges.AddRange(edges);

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

        public Task<GraphEdge?> FindEdgeByEndpointsAsync(
            Guid sourceNodeId,
            Guid targetNodeId,
            RelationType type,
            CancellationToken cancellationToken) =>
            Task.FromResult(Edges.FirstOrDefault(edge =>
                edge.SourceNodeId == sourceNodeId &&
                edge.TargetNodeId == targetNodeId &&
                edge.Type == type));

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

        public void UpdateNode(GraphNode node) => UpdatedNodes.Add(node);

        public void ProjectNodeDeletion(GraphNode node) => ProjectionDeletedNodes.Add(node);

        public void UpdateEdge(GraphEdge edge) => UpdatedEdges.Add(edge);

        public void RemoveEdge(GraphEdge edge)
        {
            RemovedEdges.Add(edge);
            Edges.Remove(edge);
        }

        public void RemoveSourceLink(GraphSourceLink link) => Links.Remove(link);

        public void AddNode(GraphNode node) => Nodes.Add(node);

        public void AddEdge(GraphEdge edge) => Edges.Add(edge);

        public void AddSourceLink(GraphSourceLink link) => Links.Add(link);

        public void RemoveNode(GraphNode node) => Nodes.Remove(node);

        public Task<GraphNode?> FindNodeByNaturalKeyAsync(
            string label,
            NodeType type,
            CancellationToken cancellationToken) =>
            Task.FromResult<GraphNode?>(null);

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
