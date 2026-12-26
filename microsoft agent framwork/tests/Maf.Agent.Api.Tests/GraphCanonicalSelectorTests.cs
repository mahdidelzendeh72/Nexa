using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.GraphRag.Infrastructure.Stages;

namespace Maf.Agent.Api.Tests;

public sealed class GraphCanonicalSelectorTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public void Node_with_more_provenance_becomes_canonical()
    {
        GraphNode few = Node("USA", Now);
        GraphNode many = Node("United States", Now);

        (GraphNode canonical, GraphNode duplicate) =
            GraphCanonicalSelector.Select(few, 1, many, 5);

        Assert.Same(many, canonical);
        Assert.Same(few, duplicate);
    }

    [Fact]
    public void Older_node_wins_when_provenance_is_equal()
    {
        GraphNode older = Node("United States", Now.AddDays(-2));
        GraphNode newer = Node("USA", Now);

        (GraphNode canonical, GraphNode duplicate) =
            GraphCanonicalSelector.Select(newer, 3, older, 3);

        Assert.Same(older, canonical);
        Assert.Same(newer, duplicate);
    }

    [Fact]
    public void Selection_is_stable_regardless_of_argument_order()
    {
        GraphNode a = Node("USA", Now);
        GraphNode b = Node("United States", Now);

        (GraphNode canonicalAb, _) = GraphCanonicalSelector.Select(a, 2, b, 2);
        (GraphNode canonicalBa, _) = GraphCanonicalSelector.Select(b, 2, a, 2);

        Assert.Same(canonicalAb, canonicalBa);
    }

    private static GraphNode Node(string label, DateTimeOffset createdAt) =>
        GraphNode.Create(
            Guid.NewGuid(),
            label,
            NodeType.From("place"),
            ConfidenceLabel.Extracted,
            createdAt);
}
