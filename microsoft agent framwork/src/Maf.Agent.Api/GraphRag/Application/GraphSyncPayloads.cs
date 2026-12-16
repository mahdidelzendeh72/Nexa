namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// اسنپ‌شاتِ کاملِ یک گره که در payloadِ Outbox سریالایز می‌شود. Sync Worker (برش ۲c)
/// آن را بدون نیاز به خواندنِ مجددِ Postgres روی Neo4j اعمال (MERGE) می‌کند.
/// </summary>
public sealed record GraphNodeSnapshot(
    Guid Id,
    string Label,
    string Type,
    string Confidence,
    Guid? MergedIntoId,
    IReadOnlyCollection<string> Aliases,
    int Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>اسنپ‌شاتِ کاملِ یک یال برای payloadِ Outbox.</summary>
public sealed record GraphEdgeSnapshot(
    Guid Id,
    Guid SourceNodeId,
    Guid TargetNodeId,
    string Type,
    double Weight,
    string Confidence,
    int Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>اسنپ‌شاتِ خلاصهٔ یک جامعه، ذیلِ <see cref="GraphCommunitySnapshot"/>.</summary>
public sealed record CommunityReportSnapshot(
    string Title,
    string Summary,
    string Model,
    int TokenUsage,
    DateTimeOffset GeneratedAt);

/// <summary>اسنپ‌شاتِ کاملِ یک جامعه برای payloadِ Outbox.</summary>
public sealed record GraphCommunitySnapshot(
    Guid Id,
    CommunityReportSnapshot? Report,
    IReadOnlyCollection<Guid> MemberNodeIds,
    int Version,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
