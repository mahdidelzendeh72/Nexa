namespace Maf.Agent.Api.GraphRag.Domain;

/// <summary>
/// یک یالِ جهت‌دار بین دو گره. وزن میزان قوّتِ رابطه است و در جریان dedup ممکن است
/// مبدأ/مقصدِ یال به گرهِ متعارف تغییر مسیر داده شود (repoint).
/// </summary>
public sealed class GraphEdge
{
    private GraphEdge()
    {
    }

    private GraphEdge(
        Guid id,
        Guid sourceNodeId,
        Guid targetNodeId,
        RelationType type,
        double weight,
        ConfidenceLabel confidence,
        DateTimeOffset createdAt)
    {
        if (sourceNodeId == Guid.Empty)
        {
            throw new ArgumentException("A source node is required.", nameof(sourceNodeId));
        }

        if (targetNodeId == Guid.Empty)
        {
            throw new ArgumentException("A target node is required.", nameof(targetNodeId));
        }

        if (sourceNodeId == targetNodeId)
        {
            throw new ArgumentException(
                "An edge cannot connect a node to itself.",
                nameof(targetNodeId));
        }

        if (!type.HasValue)
        {
            throw new ArgumentException("A relation type is required.", nameof(type));
        }

        EnsureWeightInRange(weight);

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        SourceNodeId = sourceNodeId;
        TargetNodeId = targetNodeId;
        Type = type;
        Weight = weight;
        Confidence = confidence;
        Version = 1;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public Guid SourceNodeId { get; private set; }
    public Guid TargetNodeId { get; private set; }
    public RelationType Type { get; private set; }
    public double Weight { get; private set; }
    public ConfidenceLabel Confidence { get; private set; }
    public int Version { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    public static GraphEdge Create(
        Guid id,
        Guid sourceNodeId,
        Guid targetNodeId,
        RelationType type,
        double weight,
        ConfidenceLabel confidence,
        DateTimeOffset createdAt) =>
        new(id, sourceNodeId, targetNodeId, type, weight, confidence, createdAt);

    public void Reweight(double weight, DateTimeOffset occurredAt)
    {
        EnsureWeightInRange(weight);
        if (Weight.Equals(weight))
        {
            return;
        }

        Weight = weight;
        Touch(occurredAt);
    }

    public void Reassess(ConfidenceLabel confidence, DateTimeOffset occurredAt)
    {
        if (Confidence == confidence)
        {
            return;
        }

        Confidence = confidence;
        Touch(occurredAt);
    }

    /// <summary>مبدأ یال را به گرهِ متعارف تغییر مسیر می‌دهد (در جریان dedup).</summary>
    public void RepointSource(Guid sourceNodeId, DateTimeOffset occurredAt)
    {
        if (sourceNodeId == Guid.Empty)
        {
            throw new ArgumentException("A source node is required.", nameof(sourceNodeId));
        }

        if (sourceNodeId == TargetNodeId)
        {
            throw new InvalidOperationException(
                "Repointing would connect a node to itself.");
        }

        if (SourceNodeId == sourceNodeId)
        {
            return;
        }

        SourceNodeId = sourceNodeId;
        Touch(occurredAt);
    }

    /// <summary>مقصد یال را به گرهِ متعارف تغییر مسیر می‌دهد (در جریان dedup).</summary>
    public void RepointTarget(Guid targetNodeId, DateTimeOffset occurredAt)
    {
        if (targetNodeId == Guid.Empty)
        {
            throw new ArgumentException("A target node is required.", nameof(targetNodeId));
        }

        if (targetNodeId == SourceNodeId)
        {
            throw new InvalidOperationException(
                "Repointing would connect a node to itself.");
        }

        if (TargetNodeId == targetNodeId)
        {
            return;
        }

        TargetNodeId = targetNodeId;
        Touch(occurredAt);
    }

    private static void EnsureWeightInRange(double weight)
    {
        if (double.IsNaN(weight) || double.IsInfinity(weight) || weight < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(weight),
                weight,
                "An edge weight must be a finite, non-negative number.");
        }
    }

    private void Touch(DateTimeOffset occurredAt)
    {
        Version++;
        UpdatedAt = occurredAt;
    }
}
