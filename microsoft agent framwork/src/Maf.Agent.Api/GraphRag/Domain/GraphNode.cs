namespace Maf.Agent.Api.GraphRag.Domain;

/// <summary>
/// یک گرهِ گراف دانش. منبعِ حقیقتِ آن Postgres است و هر تغییر، نسخه را بالا می‌برد
/// تا Sync Worker بتواند ترتیبِ اعمال روی Neo4j را حفظ کند.
/// </summary>
public sealed class GraphNode
{
    public const int MaxLabelLength = 1024;

    private readonly List<string> _aliases = [];

    private GraphNode()
    {
    }

    private GraphNode(
        Guid id,
        string label,
        NodeType type,
        ConfidenceLabel confidence,
        DateTimeOffset createdAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        if (!type.HasValue)
        {
            throw new ArgumentException("A node type is required.", nameof(type));
        }

        if (label.Length > MaxLabelLength)
        {
            throw new ArgumentException(
                $"A node label cannot exceed {MaxLabelLength} characters.",
                nameof(label));
        }

        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        Label = label.Trim();
        Type = type;
        Confidence = confidence;
        Version = 1;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    public Guid Id { get; private set; }
    public string Label { get; private set; } = null!;
    public NodeType Type { get; private set; }
    public ConfidenceLabel Confidence { get; private set; }

    /// <summary>
    /// وقتی این گره در جریان dedup با یک گرهِ متعارف (canonical) ادغام شود، اینجا
    /// شناسهٔ گرهِ متعارف نگه داشته می‌شود. گرهِ ادغام‌شده دیگر مستقل نیست.
    /// </summary>
    public Guid? MergedIntoId { get; private set; }

    public int Version { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>نام‌های مستعار که از گره‌های تکراریِ جذب‌شده (dedup) به‌دست آمده‌اند.</summary>
    public IReadOnlyCollection<string> Aliases => _aliases;

    public bool IsMerged => MergedIntoId.HasValue;

    public static GraphNode Create(
        Guid id,
        string label,
        NodeType type,
        ConfidenceLabel confidence,
        DateTimeOffset createdAt) =>
        new(id, label, type, confidence, createdAt);

    public void Reassess(ConfidenceLabel confidence, DateTimeOffset occurredAt)
    {
        EnsureNotMerged();
        if (Confidence == confidence)
        {
            return;
        }

        Confidence = confidence;
        Touch(occurredAt);
    }

    /// <summary>
    /// این گرهِ متعارف (canonical) یک گرهِ تکراری را در سطحِ خودِ گره جذب می‌کند:
    /// برچسبِ تکراری و نام‌های مستعارش را به‌عنوان alias نگه می‌دارد و confidence را به
    /// مطمئن‌ترِ دو طرف ارتقا می‌دهد. انتقالِ یال‌ها و provenance خارج از مرزِ این
    /// aggregate است و در سرویسِ merge انجام می‌شود.
    /// </summary>
    public void Absorb(GraphNode duplicate, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(duplicate);
        EnsureNotMerged();
        if (duplicate.Id == Id)
        {
            throw new InvalidOperationException("A node cannot absorb itself.");
        }

        bool changed = false;

        foreach (string candidate in duplicate.AliasCandidates())
        {
            if (TryAddAlias(candidate))
            {
                changed = true;
            }
        }

        ConfidenceLabel upgraded = MoreCertain(Confidence, duplicate.Confidence);
        if (upgraded != Confidence)
        {
            Confidence = upgraded;
            changed = true;
        }

        if (changed)
        {
            Touch(occurredAt);
        }
    }

    /// <summary>
    /// این گرهِ تکراری را در گرهِ متعارف ادغام می‌کند. پس از ادغام، گره نشانه‌گذاری
    /// می‌شود و تغییرات بعدی روی آن مجاز نیست.
    /// </summary>
    public void MergeInto(GraphNode canonical, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(canonical);
        if (canonical.Id == Id)
        {
            throw new InvalidOperationException("A node cannot be merged into itself.");
        }

        if (IsMerged)
        {
            throw new InvalidOperationException(
                "A node that is already merged cannot be merged again.");
        }

        MergedIntoId = canonical.Id;
        Touch(occurredAt);
    }

    /// <summary>
    /// هدفِ ادغامِ این tombstone را به یک گرهِ متعارفِ جدید تغییر می‌دهد. وقتی
    /// canonicalِ قبلیِ این گره خودش در گرهِ دیگری ادغام می‌شود استفاده می‌شود تا عمقِ
    /// زنجیرهٔ ادغام همیشه یک بماند (B→A و بعد A→C ⇒ B مستقیم به C). فقط روی گرهی که
    /// از قبل merged است معنا دارد.
    /// </summary>
    public void RedirectMergeTarget(GraphNode newCanonical, DateTimeOffset occurredAt)
    {
        ArgumentNullException.ThrowIfNull(newCanonical);
        if (!IsMerged)
        {
            throw new InvalidOperationException(
                "Only an already-merged node can be redirected to a new canonical.");
        }

        if (newCanonical.Id == Id)
        {
            throw new InvalidOperationException("A node cannot be merged into itself.");
        }

        if (newCanonical.IsMerged)
        {
            throw new InvalidOperationException(
                "A node cannot be redirected onto a merged node; the target must be canonical.");
        }

        MergedIntoId = newCanonical.Id;
        Touch(occurredAt);
    }

    private IEnumerable<string> AliasCandidates()
    {
        yield return Label;
        foreach (string alias in _aliases)
        {
            yield return alias;
        }
    }

    private bool TryAddAlias(string? candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }

        string trimmed = candidate.Trim();
        if (trimmed.Length > MaxLabelLength)
        {
            trimmed = trimmed[..MaxLabelLength];
        }

        if (string.Equals(trimmed, Label, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (_aliases.Any(alias =>
                string.Equals(alias, trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        _aliases.Add(trimmed);
        return true;
    }

    private static ConfidenceLabel MoreCertain(ConfidenceLabel left, ConfidenceLabel right) =>
        (ConfidenceLabel)Math.Min((int)left, (int)right);

    private void EnsureNotMerged()
    {
        if (IsMerged)
        {
            throw new InvalidOperationException(
                "A merged node is read-only and cannot be modified.");
        }
    }

    private void Touch(DateTimeOffset occurredAt)
    {
        Version++;
        UpdatedAt = occurredAt;
    }
}
