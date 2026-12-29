namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// یک موجودیتِ خامِ استخراج‌شده از متن (پیش از resolve/ساختِ گرهِ دامنه).
/// <see cref="Type"/> واژگانِ باز است و ممکن است خارج از واژگانِ پایه باشد.
/// </summary>
public sealed record ExtractedEntity(string Name, string Type, string Description);

/// <summary>
/// یک رابطهٔ خامِ استخراج‌شده بین دو موجودیت (با ارجاع به نامِ آن‌ها، نه شناسه).
/// <see cref="Strength"/> شدتِ رابطه است که بعداً به وزنِ یال نگاشته می‌شود.
/// </summary>
public sealed record ExtractedRelationship(
    string Source,
    string Target,
    string Type,
    string Description,
    double Strength);

/// <summary>خروجیِ استخراج از یک chunk: موجودیت‌ها، رابطه‌ها و توکنِ مصرف‌شده.</summary>
public sealed record GraphExtractionResult(
    IReadOnlyList<ExtractedEntity> Entities,
    IReadOnlyList<ExtractedRelationship> Relationships,
    long Tokens)
{
    public static GraphExtractionResult Empty { get; } = new([], [], 0);
}

/// <summary>
/// استخراجگرِ گراف از متنِ یک chunk. پیاده‌سازی مسئولِ ساختِ پرامپت، صدا زدنِ مدل،
/// پارسِ خروجی و شمارشِ توکن است. وقتی استخراج غیرفعال باشد باید
/// <see cref="GraphExtractionResult.Empty"/> برگرداند.
/// </summary>
public interface IGraphEntityExtractor
{
    bool IsEnabled { get; }

    Task<GraphExtractionResult> ExtractAsync(string chunkText, CancellationToken cancellationToken);
}

/// <summary>
/// نتیجهٔ خامِ استخراج را به گره/یالِ دامنه resolve و از طریقِ مسیرِ نوشتن ثبت می‌کند
/// (بدونِ <c>SaveChanges</c>؛ ذخیرهٔ اتمی را فراخواننده انجام می‌دهد). حالتِ resolve را
/// در طولِ یک سند نگه می‌دارد، پس به‌ازای هر سند یک نمونهٔ scoped لازم است. گره‌ها با
/// کلیدِ طبیعیِ (Label+Type) و یال‌ها با (مبدأ+مقصد+نوع) upsert می‌شوند و وزنِ یال‌های
/// تکراری جمع می‌شود.
/// </summary>
public interface IGraphExtractionPersister
{
    /// <summary>تعدادِ گره‌های یکتای لمس‌شده در این سند (موجود یا نوساخته).</summary>
    int NodeCount { get; }

    /// <summary>تعدادِ یال‌های یکتای لمس‌شده در این سند.</summary>
    int EdgeCount { get; }

    Task PersistChunkAsync(
        Guid documentId,
        long chunkId,
        string sourceHash,
        GraphExtractionResult extraction,
        CancellationToken cancellationToken);

    /// <summary>
    /// حافظهٔ resolveِ درون‌سندی (گره/یالِ دیده‌شده) را پاک می‌کند. پس از هر
    /// <c>ChangeTracker.Clear()</c> باید صدا زده شود تا ارجاع‌های detached‌شده کنار
    /// بروند و چانک‌های بعدی دوباره از دیتابیس resolve کنند.
    /// </summary>
    void Reset();
}
