using Maf.Agent.Api.GraphRag.Domain;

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

/// <summary>
/// نتیجهٔ تطبیقِ خوشه‌های نو با جامعه‌های موجود. <see cref="ReportTargets"/> شناسهٔ
/// جامعه‌هایی است که باید report (دوباره) ساخته شود (نو، یا churnِ اعضا از آستانه بیشتر)؛
/// بقیهٔ شمارنده‌ها برای لاگ/رصد هستند.
/// </summary>
public sealed record GraphCommunityReconciliationResult(
    IReadOnlyList<Guid> ReportTargets,
    int Created,
    int Updated,
    int Removed,
    int Unchanged);

/// <summary>
/// خوشه‌های خامِ حاصل از <see cref="ICommunityDetector"/> را با جامعه‌های موجود تطبیق
/// می‌دهد و با حفظِ شناسهٔ پایدار (تطبیق بر اساسِ هم‌پوشانیِ اعضا) آن‌ها را ذخیره می‌کند:
/// خوشهٔ منطبق همان شناسه را نگه می‌دارد، خوشهٔ بی‌منطبق جامعهٔ جدید می‌شود و جامعهٔ
/// بی‌منطبق حذف می‌شود. <c>SaveChanges</c> را خودش صدا می‌زند.
/// </summary>
public interface IGraphCommunityReconciler
{
    Task<GraphCommunityReconciliationResult> ReconcileAsync(
        IReadOnlyList<IReadOnlyList<Guid>> clusters,
        CancellationToken cancellationToken);
}

/// <summary>یک عضوِ جامعه برای ساختِ گزارش (برچسب و نوعِ گره).</summary>
public sealed record CommunityReportMember(string Label, string Type);

/// <summary>یک رابطهٔ درونِ جامعه (بینِ دو عضو) برای غنی‌کردنِ پرامپتِ گزارش.</summary>
public sealed record CommunityReportRelationship(string Source, string Type, string Target);

/// <summary>
/// ورودیِ خالصِ ساختِ گزارشِ یک جامعه: اعضا (برچسب/نوع) و روابطِ بینشان. مستقل از
/// زیرساخت تا <see cref="IGraphCommunityReportGenerator"/> قابلِ‌تست بماند.
/// </summary>
public sealed class CommunityReportContext
{
    public CommunityReportContext(
        IReadOnlyList<CommunityReportMember> members,
        IReadOnlyList<CommunityReportRelationship> relationships)
    {
        Members = members ?? throw new ArgumentNullException(nameof(members));
        Relationships = relationships ?? throw new ArgumentNullException(nameof(relationships));
    }

    public IReadOnlyList<CommunityReportMember> Members { get; }

    public IReadOnlyList<CommunityReportRelationship> Relationships { get; }
}

/// <summary>
/// برای یک جامعه عنوان و خلاصه می‌سازد. جامعه‌های بزرگ‌تر از آستانه با LLM؛ جامعه‌های
/// کوچک (مثلِ تک‌گره) یا وقتی LLM در دسترس نیست، گزارشِ مشتق از برچسبِ گره‌ها (بدونِ هزینه).
/// </summary>
public interface IGraphCommunityReportGenerator
{
    Task<CommunityReport> GenerateAsync(
        CommunityReportContext context,
        CancellationToken cancellationToken);
}

/// <summary>
/// برای فهرستی از جامعه‌ها (خروجیِ reconciliation) گزارش می‌سازد: اعضا و روابطشان را از
/// Postgres می‌خواند، با <see cref="IGraphCommunityReportGenerator"/> گزارش می‌گیرد و روی
/// جامعه ذخیره می‌کند (و به Neo4j سینک می‌شود). <c>SaveChanges</c> را خودش صدا می‌زند.
/// </summary>
public interface IGraphCommunityReportService
{
    Task GenerateAsync(IReadOnlyList<Guid> communityIds, CancellationToken cancellationToken);
}
