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
            GraphCanonicalSelector.Select(few, 0, 1, many, 0, 5);

        Assert.Same(many, canonical);
        Assert.Same(few, duplicate);
    }

    [Fact]
    public void Established_canonical_with_more_dependents_wins_over_provenance()
    {
        // established از قبل گره‌هایی را جذب کرده (dependent دارد) ولی provenanceِ کمتری
        // دارد؛ باید همچنان canonical بماند تا به tombstone تنزل نکند و زنجیره ساخته نشود.
        GraphNode established = Node("United States", Now);
        GraphNode other = Node("USA", Now);

        (GraphNode canonical, GraphNode duplicate) =
            GraphCanonicalSelector.Select(established, 2, 1, other, 0, 9);

        Assert.Same(established, canonical);
        Assert.Same(other, duplicate);
    }

    [Fact]
    public void Older_node_wins_when_provenance_is_equal()
    {
        GraphNode older = Node("United States", Now.AddDays(-2));
        GraphNode newer = Node("USA", Now);

        (GraphNode canonical, GraphNode duplicate) =
            GraphCanonicalSelector.Select(newer, 0, 3, older, 0, 3);

        Assert.Same(older, canonical);
        Assert.Same(newer, duplicate);
    }

    [Fact]
    public void Selection_is_stable_regardless_of_argument_order()
    {
        GraphNode a = Node("USA", Now);
        GraphNode b = Node("United States", Now);

        (GraphNode canonicalAb, _) = GraphCanonicalSelector.Select(a, 0, 2, b, 0, 2);
        (GraphNode canonicalBa, _) = GraphCanonicalSelector.Select(b, 0, 2, a, 0, 2);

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
