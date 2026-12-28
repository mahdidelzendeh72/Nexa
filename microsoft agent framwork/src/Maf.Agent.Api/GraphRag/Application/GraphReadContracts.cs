namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// یک نمای فقط‌خواندنیِ گرافِ فعال برای نمایش در فرانت: گره‌های غیرِ merged، یال‌های
/// بینِ آن‌ها، و جامعه‌ها. رنگ‌ها سمتِ کلاینت از روی <see cref="GraphNodeView.CommunityId"/>
/// و <see cref="GraphNodeView.Type"/> ساخته می‌شوند؛ این قرارداد فقط داده را می‌دهد.
/// </summary>
public sealed record GraphSnapshot(
    IReadOnlyList<GraphNodeView> Nodes,
    IReadOnlyList<GraphEdgeView> Edges,
    IReadOnlyList<GraphCommunityView> Communities);

/// <summary>یک گرهِ فعالِ گراف برای نمایش. <paramref name="CommunityId"/> در صورتی که
/// گره عضوِ هیچ جامعه‌ای نباشد <c>null</c> است.</summary>
public sealed record GraphNodeView(
    Guid Id,
    string Label,
    string Type,
    string Confidence,
    Guid? CommunityId);

/// <summary>یک یالِ گراف بینِ دو گرهِ فعال.</summary>
public sealed record GraphEdgeView(
    Guid Id,
    Guid Source,
    Guid Target,
    string Type,
    double Weight,
    string Confidence);

/// <summary>خلاصهٔ یک جامعه برای لیستِ کناری: عنوانِ گزارش (در صورت وجود) و تعدادِ اعضا.</summary>
public sealed record GraphCommunityView(
    Guid Id,
    string? Title,
    int MemberCount);

/// <summary>
/// یک شاهد (provenance): از کدام سند/چانک این گره یا یال استنتاج شده و با چه متنی.
/// برای بخشِ «شاهدها» در کارتِ جزئیات استفاده می‌شود.
/// </summary>
public sealed record SourceEvidenceView(
    Guid DocumentId,
    string? DocumentName,
    long? ChunkId,
    string SourceType,
    string? Snippet,
    double Strength);

/// <summary>
/// جزئیاتِ یک گره برای کارتِ جزئیات: به‌همراه نام‌های مستعار (از گره‌های merge‌شده) و
/// شاهدهایی که گره از آن‌ها استنتاج شده است.
/// </summary>
public sealed record GraphNodeDetailView(
    Guid Id,
    string Label,
    string Type,
    string Confidence,
    IReadOnlyList<string> Aliases,
    IReadOnlyList<SourceEvidenceView> Evidence);

/// <summary>جزئیاتِ یک یال: نوع/وزن/confidence، برچسبِ دو سر، و شاهدها.</summary>
public sealed record GraphEdgeDetailView(
    Guid Id,
    Guid Source,
    Guid Target,
    string? SourceLabel,
    string? TargetLabel,
    string Type,
    double Weight,
    string Confidence,
    IReadOnlyList<SourceEvidenceView> Evidence);

/// <summary>یک عضوِ جامعه برای فهرستِ اعضا در کارتِ جامعه.</summary>
public sealed record GraphCommunityMemberView(
    Guid Id,
    string Label,
    string Type);

/// <summary>جزئیاتِ یک جامعه: گزارشِ تولیدشده (عنوان/خلاصه/مدل/توکن) و فهرستِ اعضا.</summary>
public sealed record GraphCommunityDetailView(
    Guid Id,
    string? Title,
    string? Summary,
    string? Model,
    int? TokenUsage,
    DateTimeOffset? GeneratedAt,
    IReadOnlyList<GraphCommunityMemberView> Members);
