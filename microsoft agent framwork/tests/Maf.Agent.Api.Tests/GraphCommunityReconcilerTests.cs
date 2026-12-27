using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.GraphRag.Infrastructure.Communities;
using Microsoft.Extensions.Options;

namespace Maf.Agent.Api.Tests;

public sealed class GraphCommunityReconcilerTests
{
    private static readonly Guid A = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = Guid.Parse("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid C = Guid.Parse("00000000-0000-0000-0000-00000000000c");
    private static readonly Guid D = Guid.Parse("00000000-0000-0000-0000-00000000000d");
    private static readonly Guid E = Guid.Parse("00000000-0000-0000-0000-00000000000e");
    private static readonly Guid X = Guid.Parse("00000000-0000-0000-0000-0000000000f1");
    private static readonly Guid Y = Guid.Parse("00000000-0000-0000-0000-0000000000f2");
    private static readonly Guid Z = Guid.Parse("00000000-0000-0000-0000-0000000000f3");
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public async Task Creates_a_community_for_every_cluster_including_singletons()
    {
        FakeRepository repository = new();

        GraphCommunityReconciliationResult result = await Reconciler(repository)
            .ReconcileAsync([[A, B, C], [D]], CancellationToken.None);

        // حتی خوشهٔ تک‌عضوی هم جامعه و شناسه می‌گیرد (تصمیمِ LLM بعداً در report).
        Assert.Equal(2, result.Created);
        Assert.Equal(2, repository.Added.Count);
        Assert.All(repository.Added, community => Assert.Contains(community.Id, result.ReportTargets));
    }

    [Fact]
    public async Task Reuses_the_existing_id_and_regenerates_report_on_large_churn()
    {
        FakeRepository repository = new();
        GraphCommunity existing = Community([A, B, C, D]);
        repository.Seed(existing);

        GraphCommunityReconciliationResult result = await Reconciler(repository)
            .ReconcileAsync([[A, B, C, E]], CancellationToken.None);

        Assert.Equal(1, result.Updated);
        Assert.Empty(repository.Added);
        Assert.Contains(existing, repository.Updated);
        Assert.Equal([A, B, C, E], existing.MemberNodeIds.OrderBy(id => id));
        // churn = 1 - 3/5 = 0.4 > 0.1 ⇒ report بازساخته می‌شود.
        Assert.Contains(existing.Id, result.ReportTargets);
    }

    [Fact]
    public async Task Keeps_the_report_when_churn_is_below_the_threshold()
    {
        FakeRepository repository = new();
        GraphCommunity existing = Community([A, B, C, D]);
        repository.Seed(existing);

        GraphCommunityReconciliationResult result = await Reconciler(repository, churnThreshold: 0.5)
            .ReconcileAsync([[A, B, C, E]], CancellationToken.None);

        Assert.Equal(1, result.Updated);
        // churn = 0.4 ≤ 0.5 ⇒ عضوها به‌روز می‌شوند ولی report نگه داشته می‌شود.
        Assert.DoesNotContain(existing.Id, result.ReportTargets);
    }

    [Fact]
    public async Task Removes_an_existing_community_with_no_match()
    {
        FakeRepository repository = new();
        GraphCommunity orphan = Community([X, Y, Z]);
        repository.Seed(orphan);

        GraphCommunityReconciliationResult result = await Reconciler(repository)
            .ReconcileAsync([[A, B, C]], CancellationToken.None);

        Assert.Equal(1, result.Created);
        Assert.Equal(1, result.Removed);
        Assert.Contains(orphan, repository.Removed);
    }

    [Fact]
    public async Task Leaves_an_unchanged_community_untouched()
    {
        FakeRepository repository = new();
        GraphCommunity existing = Community([A, B, C]);
        repository.Seed(existing);

        GraphCommunityReconciliationResult result = await Reconciler(repository)
            .ReconcileAsync([[A, B, C]], CancellationToken.None);

        Assert.Equal(1, result.Unchanged);
        Assert.Empty(repository.Updated);
        Assert.Empty(repository.Removed);
        Assert.Empty(result.ReportTargets);
    }

    private static GraphCommunity Community(IReadOnlyList<Guid> members)
    {
        GraphCommunity community = GraphCommunity.Create(Guid.NewGuid(), Now);
        foreach (Guid member in members)
        {
            community.AddMember(member, Now);
        }

        return community;
    }

    private static GraphCommunityReconciler Reconciler(
        FakeRepository repository,
        double matchThreshold = 0.5,
        double churnThreshold = 0.1,
        int minCommunitySize = 2) =>
        new(
            repository,
            repository,
            TimeProvider.System,
            Options.Create(new GraphCommunityOptions
            {
                MatchThreshold = matchThreshold,
                ReportChurnThreshold = churnThreshold,
                MinCommunitySize = minCommunitySize,
            }));

    private sealed class FakeRepository : IGraphWriteRepository, IGraphUnitOfWork
    {
        private readonly List<GraphCommunity> _communities = [];

        public List<GraphCommunity> Added { get; } = [];
        public List<GraphCommunity> Updated { get; } = [];
        public List<GraphCommunity> Removed { get; } = [];

        public void Seed(GraphCommunity community) => _communities.Add(community);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<IReadOnlyList<GraphCommunity>> GetCommunitiesAsync(
            CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<GraphCommunity>>([.. _communities]);

        public void AddCommunity(GraphCommunity community)
        {
            Added.Add(community);
            _communities.Add(community);
        }

        public void UpdateCommunity(GraphCommunity community) => Updated.Add(community);

        public void RemoveCommunity(GraphCommunity community)
        {
            Removed.Add(community);
            _communities.Remove(community);
        }

        public Task<GraphNode?> FindNodeAsync(Guid id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<GraphEdge?> FindEdgeAsync(Guid id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<GraphCommunity?> FindCommunityAsync(
            Guid id,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<GraphNode?> FindNodeByNaturalKeyAsync(
            string label,
            NodeType type,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<GraphEdge?> FindEdgeByEndpointsAsync(
            Guid sourceNodeId,
            Guid targetNodeId,
            RelationType type,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void AddNode(GraphNode node) => throw new NotSupportedException();

        public void UpdateNode(GraphNode node) => throw new NotSupportedException();

        public void RemoveNode(GraphNode node) => throw new NotSupportedException();

        public void ProjectNodeDeletion(GraphNode node) => throw new NotSupportedException();

        public void AddEdge(GraphEdge edge) => throw new NotSupportedException();

        public void UpdateEdge(GraphEdge edge) => throw new NotSupportedException();

        public void RemoveEdge(GraphEdge edge) => throw new NotSupportedException();

        public void AddSourceLink(GraphSourceLink link) => throw new NotSupportedException();

        public Task<IReadOnlyList<GraphSourceLink>> GetSourceLinksByDocumentAsync(
            Guid documentId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<GraphSourceLink>> GetSourceLinksByEntityAsync(
            GraphEntityKind entityKind,
            Guid entityId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<GraphEdge>> GetIncidentEdgesAsync(
            Guid nodeId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> CountNodesMergedIntoAsync(
            Guid canonicalId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<GraphNode>> GetNodesMergedIntoAsync(
            Guid canonicalId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<int> CountOtherDocumentSourceLinksAsync(
            GraphEntityKind entityKind,
            Guid entityId,
            Guid documentId,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public void RemoveSourceLink(GraphSourceLink link) => throw new NotSupportedException();
    }
}
