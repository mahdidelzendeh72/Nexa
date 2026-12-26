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
