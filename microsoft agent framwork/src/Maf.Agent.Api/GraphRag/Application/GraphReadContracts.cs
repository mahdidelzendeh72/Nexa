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
