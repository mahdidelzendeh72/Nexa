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
