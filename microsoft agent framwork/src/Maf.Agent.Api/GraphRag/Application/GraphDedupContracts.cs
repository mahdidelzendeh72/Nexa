using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// داوریِ نهاییِ dedup: تصمیم می‌گیرد آیا دو گره واقعاً به یک مفهوم/موجودیتِ یکسان اشاره
/// می‌کنند یا نه. برای حفظِ دقتِ بالا (precision-first) تنها وقتی تأیید می‌کند که مطمئن
/// باشد؛ در صورتِ شک یا در دسترس نبودنِ مدل، <c>false</c> برمی‌گرداند تا ادغامِ اشتباه رخ ندهد.
/// </summary>
public interface IGraphDuplicateAdjudicator
{
    Task<bool> AreSameEntityAsync(
        GraphNode left,
        GraphNode right,
        CancellationToken cancellationToken);
}

/// <summary>
/// کاندیدهای ادغام را برای یک گره می‌یابد: گره‌های هم‌نوعِ غیرِادغام‌شده‌ای که برچسبشان
/// از نظرِ شباهتِ trigram بالای آستانه است. خودِ گره در نتیجه نمی‌آید. این لایه فقط
/// کاندیدِ ارزان تولید می‌کند؛ تصمیمِ نهایی با <see cref="IGraphDuplicateAdjudicator"/> است.
/// </summary>
public interface IGraphDuplicateCandidateSource
{
    Task<IReadOnlyList<GraphNode>> FindCandidatesAsync(
        GraphNode node,
        CancellationToken cancellationToken);
}
