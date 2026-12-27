using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Infrastructure.Communities;

namespace Maf.Agent.Api.Tests;

public sealed class LeidenCommunityDetectorTests
{
    private static readonly Guid A = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = Guid.Parse("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid C = Guid.Parse("00000000-0000-0000-0000-00000000000c");
    private static readonly Guid D = Guid.Parse("00000000-0000-0000-0000-00000000000d");
    private static readonly Guid E = Guid.Parse("00000000-0000-0000-0000-00000000000e");
    private static readonly Guid F = Guid.Parse("00000000-0000-0000-0000-00000000000f");

    private readonly LeidenCommunityDetector _detector = new();

    [Fact]
    public void Splits_two_dense_clusters_joined_by_a_weak_bridge()
    {
        CommunityDetectionGraph graph = Barbell();

        IReadOnlyList<IReadOnlyList<Guid>> communities = _detector.Detect(graph);

        Assert.Equal(
            Partition([A, B, C], [D, E, F]),
            Partition([.. communities]));
    }

    [Fact]
    public void Puts_isolated_nodes_in_their_own_communities()
    {
        IReadOnlyList<IReadOnlyList<Guid>> communities =
            _detector.Detect(new CommunityDetectionGraph([A, B, C], []));

        Assert.Equal(Partition([A], [B], [C]), Partition([.. communities]));
    }

    [Fact]
    public void Is_deterministic_and_independent_of_input_order()
    {
        CommunityDetectionGraph shuffled = new(
            [F, C, A, E, B, D],
            [
                Edge(C, D, 1),
                Edge(F, E, 10), Edge(D, F, 10), Edge(E, D, 10),
                Edge(C, A, 10), Edge(B, A, 10), Edge(C, B, 10),
            ]);

        Assert.Equal(
            Partition([.. _detector.Detect(Barbell())]),
            Partition([.. _detector.Detect(shuffled)]));
    }

    [Fact]
    public void Returns_empty_for_an_empty_graph()
    {
        Assert.Empty(_detector.Detect(new CommunityDetectionGraph([], [])));
    }

    [Fact]
    public void Guarantees_every_community_is_connected()
    {
        // دو مثلث که هرکدام به‌تنهایی چگال‌اند، به‌علاوهٔ یک پلِ ضعیف.
        CommunityDetectionGraph graph = Barbell();

        IReadOnlyList<IReadOnlyList<Guid>> communities = _detector.Detect(graph);

        foreach (IReadOnlyList<Guid> community in communities)
        {
            Assert.True(
                IsConnected(community, graph.Edges),
                $"Community [{string.Join(",", community)}] is not connected.");
        }
    }

    private static CommunityDetectionGraph Barbell() =>
        new(
            [A, B, C, D, E, F],
            [
                Edge(A, B, 10), Edge(B, C, 10), Edge(A, C, 10),
                Edge(D, E, 10), Edge(E, F, 10), Edge(D, F, 10),
                Edge(C, D, 1),
            ]);

    private static CommunityDetectionEdge Edge(Guid source, Guid target, double weight) =>
        new(source, target, weight);

    private static bool IsConnected(
        IReadOnlyList<Guid> members,
        IReadOnlyList<CommunityDetectionEdge> edges)
    {
        if (members.Count <= 1)
        {
            return true;
        }

        var memberSet = members.ToHashSet();
        var adjacency = members.ToDictionary(id => id, _ => new List<Guid>());
        foreach (CommunityDetectionEdge edge in edges)
        {
            if (memberSet.Contains(edge.Source) && memberSet.Contains(edge.Target))
            {
                adjacency[edge.Source].Add(edge.Target);
                adjacency[edge.Target].Add(edge.Source);
            }
        }

        var visited = new HashSet<Guid>();
        var queue = new Queue<Guid>();
        queue.Enqueue(members[0]);
        visited.Add(members[0]);
        while (queue.Count > 0)
        {
            foreach (Guid neighbor in adjacency[queue.Dequeue()])
            {
                if (visited.Add(neighbor))
                {
                    queue.Enqueue(neighbor);
                }
            }
        }

        return visited.Count == members.Count;
    }

    private static HashSet<string> Partition(params IReadOnlyList<Guid>[] communities) =>
        [.. communities.Select(members =>
            string.Join(",", members.OrderBy(id => id)))];
}
