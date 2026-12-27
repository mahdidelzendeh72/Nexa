namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>یک یالِ وزن‌دارِ بدونِ‌جهت برای ورودیِ تشخیصِ جامعه.</summary>
public sealed record CommunityDetectionEdge(Guid Source, Guid Target, double Weight);

/// <summary>
/// گرافِ ورودیِ تشخیصِ جامعه: فقط گره‌های فعال (غیرِ merged) و یال‌های بینشان. ساختارِ
/// خالص و مستقل از زیرساخت تا الگوریتم قابلِ‌تست بماند.
/// </summary>
public sealed class CommunityDetectionGraph
{
    public CommunityDetectionGraph(
        IReadOnlyList<Guid> nodes,
        IReadOnlyList<CommunityDetectionEdge> edges)
    {
        Nodes = nodes ?? throw new ArgumentNullException(nameof(nodes));
        Edges = edges ?? throw new ArgumentNullException(nameof(edges));
    }

    public IReadOnlyList<Guid> Nodes { get; }

    public IReadOnlyList<CommunityDetectionEdge> Edges { get; }
}

/// <summary>
/// گرافِ فعال را به افرازِ تختِ جامعه‌ها تقسیم می‌کند. خروجی صرفاً مجموعه‌ای از خوشه‌هاست؛
/// هویت و پایداریِ شناسهٔ جامعه کارِ این نیست و در لایهٔ reconciliation انجام می‌شود.
/// قطعی است: ورودیِ یکسان ⇒ افرازِ یکسان، مستقل از ترتیبِ گره/یالِ ورودی. پیاده‌سازیِ
/// فعلی در C# است؛ بعداً می‌تواند با Leiden/GDS پشتِ همین interface جایگزین شود.
/// </summary>
public interface ICommunityDetector
{
    IReadOnlyList<IReadOnlyList<Guid>> Detect(CommunityDetectionGraph graph);
}
