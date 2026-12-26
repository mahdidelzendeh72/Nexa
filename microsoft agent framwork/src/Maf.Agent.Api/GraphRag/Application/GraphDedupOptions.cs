namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// تنظیماتِ dedup/mergeِ گراف. کاندیدیابی با شباهتِ trigram (pg_trgm) بینِ گره‌های
/// هم‌نوع انجام می‌شود و داوریِ نهایی با LLM است (precision-first). این مرحله در انتهای
/// پایپلاینِ ingestion و فقط روی گره‌های همان سند اجرا می‌شود.
/// </summary>
public sealed class GraphDedupOptions
{
    public const string SectionName = "GraphRag:Dedup";

    /// <summary>وقتی false باشد مرحلهٔ dedup کاری نمی‌کند.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// حداقلِ شباهتِ trigram (۰ تا ۱) برای اینکه یک جفتِ هم‌نوع «کاندیدِ» ادغام شود و
    /// به داوریِ LLM برود. بالاتر = کاندیدهای کمتر و دقیق‌تر.
    /// </summary>
    public double SimilarityThreshold { get; set; } = 0.6;

    /// <summary>سقفِ تعدادِ کاندید برای هر گره (مهارِ فراخوانیِ LLM).</summary>
    public int MaxCandidatesPerNode { get; set; } = 5;
}
