namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// تنظیماتِ استخراجِ گراف با LLM. این مرحله در پس‌زمینه اجرا می‌شود؛ پس clientِ خود را
/// از همین تنظیمات می‌سازد و به <c>SelectedChatClient</c> (وابسته به HTTP-context)
/// تکیه نمی‌کند. خروجیِ مدل به‌صورتِ structured JSON (با JSON Schema) گرفته می‌شود.
/// وقتی <see cref="Provider"/> برابرِ <c>None</c> باشد استخراج غیرفعال است و مرحلهٔ
/// گراف بدون گره/یال تکمیل می‌شود.
/// </summary>
public sealed class GraphRagExtractionOptions
{
    public const string SectionName = "GraphRag:Extraction";

    /// <summary><c>None</c> (غیرفعال) یا <c>Ollama</c>.</summary>
    public string Provider { get; set; } = "None";

    public string Endpoint { get; set; } = "http://localhost:11434/";

    public string Model { get; set; } = "qwen2.5";

    public string? ApiKey { get; set; }

    /// <summary>تعدادِ دورهای gleaning (تلاشِ اضافه برای یافتنِ موجودیت‌های جامانده).</summary>
    public int MaxGleanings { get; set; } = 1;
}
