namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>الگوریتمِ تشخیصِ جامعه.</summary>
public enum CommunityAlgorithm
{
    /// <summary>Leiden — با تضمینِ جامعه‌های متصل (پیش‌فرض).</summary>
    Leiden = 0,

    /// <summary>Louvain — ساده‌تر، بدونِ تضمینِ اتصال.</summary>
    Louvain = 1,
}

/// <summary>
/// تنظیماتِ تشخیص و نگه‌داشتِ جامعه. تشخیص در انتهای پایپلاینِ ingestion (بعد از dedup)
/// و فقط وقتی گراف تغییر کرده باشد اجرا می‌شود؛ خروجی به جامعه‌های موجود تطبیق داده
/// می‌شود تا شناسه‌ها پایدار بمانند و report فقط برای جامعه‌های نو/تغییرکرده بازسازی شود.
/// </summary>
public sealed class GraphCommunityOptions
{
    public const string SectionName = "GraphRag:Community";

    /// <summary>وقتی false باشد مرحلهٔ جامعه کاری نمی‌کند.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>الگوریتمِ تشخیص (پیش‌فرض Leiden).</summary>
    public CommunityAlgorithm Algorithm { get; set; } = CommunityAlgorithm.Leiden;

    /// <summary>
    /// حداقلِ اندازهٔ جامعه برای ساختِ report با LLM. جامعه‌های کوچک‌تر از این (مثلِ
    /// تک‌گره) هم جامعه و شناسه می‌گیرند، ولی reportشان بدونِ LLM و مستقیم از برچسبِ
    /// گره‌هایشان ساخته می‌شود تا هزینه هدر نرود. پیش‌فرض ۲.
    /// </summary>
    public int MinCommunitySize { get; set; } = 2;

    /// <summary>
    /// حداقلِ شباهتِ Jaccardِ اعضا (۰ تا ۱) برای اینکه یک خوشهٔ نو «همان جامعهٔ موجود»
    /// حساب شود و شناسه‌اش حفظ شود. زیرِ این مقدار، خوشه یک جامعهٔ جدید می‌شود.
    /// </summary>
    public double MatchThreshold { get; set; } = 0.5;

    /// <summary>
    /// حداقلِ churnِ اعضا (۰ تا ۱، برابرِ ۱ − Jaccardِ قدیم/نو) برای اینکه reportِ یک
    /// جامعهٔ تطبیق‌یافته دوباره با LLM ساخته شود. زیرِ این مقدار، reportِ قبلی نگه داشته
    /// می‌شود (صرفه‌جوییِ هزینهٔ LLM).
    /// </summary>
    public double ReportChurnThreshold { get; set; } = 0.1;
}
