namespace Maf.Agent.Api.GraphRag.Domain;

/// <summary>
/// یک نوعِ گره به‌صورت واژگانِ باز (open vocabulary). مقدار همواره trim و
/// lowercase می‌شود تا نوع‌های هم‌معنا (مثل <c>Code</c> و <c>code</c>) یکسان ذخیره
/// شوند. مدل می‌تواند هر زمان نوع تازه‌ای تولید کند؛ ثابت‌های شناخته‌شده صرفاً برای
/// خوانایی کد هستند و مقدار را محدود نمی‌کنند.
/// </summary>
public readonly struct NodeType : IEquatable<NodeType>
{
    public const int MaxLength = 128;

    private NodeType(string value) => Value = value;

    public string Value { get; }

    public bool HasValue => !string.IsNullOrEmpty(Value);

    public static NodeType From(string value) =>
        new(GraphVocabulary.Normalize(value, nameof(NodeType)));

    public static NodeType Document => From("document");
    public static NodeType Concept => From("concept");
    public static NodeType Paper => From("paper");
    public static NodeType Image => From("image");
    public static NodeType Video => From("video");
    public static NodeType Code => From("code");
    public static NodeType Rationale => From("rationale");

    public bool Equals(NodeType other) =>
        string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is NodeType other && Equals(other);

    public override int GetHashCode() =>
        Value is null ? 0 : StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value ?? string.Empty;

    public static bool operator ==(NodeType left, NodeType right) => left.Equals(right);

    public static bool operator !=(NodeType left, NodeType right) => !left.Equals(right);
}

/// <summary>
/// نوعِ رابطهٔ یال به‌صورت واژگانِ باز. مانند <see cref="NodeType"/> مقدار
/// trim و lowercase می‌شود و قابل توسعه توسط مدل است.
/// </summary>
public readonly struct RelationType : IEquatable<RelationType>
{
    public const int MaxLength = 128;

    private RelationType(string value) => Value = value;

    public string Value { get; }

    public bool HasValue => !string.IsNullOrEmpty(Value);

    public static RelationType From(string value) =>
        new(GraphVocabulary.Normalize(value, nameof(RelationType)));

    public static RelationType References => From("references");
    public static RelationType Inherits => From("inherits");
    public static RelationType Imports => From("imports");
    public static RelationType Calls => From("calls");
    public static RelationType Contains => From("contains");
    public static RelationType ConceptuallyRelatedTo => From("conceptually-related-to");
    public static RelationType Defines => From("defines");
    public static RelationType Method => From("method");
    public static RelationType SpecificallySimilarTo => From("specifically-similar-to");

    public bool Equals(RelationType other) =>
        string.Equals(Value, other.Value, StringComparison.Ordinal);

    public override bool Equals(object? obj) => obj is RelationType other && Equals(other);

    public override int GetHashCode() =>
        Value is null ? 0 : StringComparer.Ordinal.GetHashCode(Value);

    public override string ToString() => Value ?? string.Empty;

    public static bool operator ==(RelationType left, RelationType right) => left.Equals(right);

    public static bool operator !=(RelationType left, RelationType right) => !left.Equals(right);
}

internal static class GraphVocabulary
{
    public static string Normalize(string value, string typeName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, typeName);

        string normalized = value.Trim().ToLowerInvariant();
        if (normalized.Length > NodeType.MaxLength)
        {
            throw new ArgumentException(
                $"A {typeName} value cannot exceed {NodeType.MaxLength} characters.",
                typeName);
        }

        foreach (char character in normalized)
        {
            if (char.IsControl(character))
            {
                throw new ArgumentException(
                    $"A {typeName} value cannot contain control characters.",
                    typeName);
            }
        }

        return normalized;
    }
}

/// <summary>
/// برچسب اطمینان روی گره یا یال: استخراج‌شدهٔ قطعی، استنتاج‌شده، یا مبهم.
/// معنای بسته و معدودی دارد؛ به‌همین دلیل enum ثابت است (برخلاف نوع‌های باز).
/// </summary>
public enum ConfidenceLabel
{
    /// <summary>یقین؛ مستقیماً از متن استخراج شده است.</summary>
    Extracted,

    /// <summary>استنتاج‌شده؛ از روی شواهد نتیجه‌گیری شده است.</summary>
    Inferred,

    /// <summary>مبهم؛ نیازمند بازبینی است.</summary>
    Ambiguous,
}

/// <summary>نوع موجودیتِ گرافی که در Outbox ردیابی می‌شود.</summary>
public enum GraphEntityKind
{
    Node,
    Edge,
    Community,
}

/// <summary>عملیات نوشتنی که باید به Neo4j سینک شود.</summary>
public enum GraphSyncOperation
{
    Insert,
    Update,
    Delete,
}

/// <summary>وضعیت یک رکورد Outbox در مسیر سینک به Neo4j.</summary>
public enum GraphSyncStatus
{
    Pending,
    Synced,
    Failed,
}
