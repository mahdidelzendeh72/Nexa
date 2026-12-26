using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.GraphRag.Infrastructure.Stages;

/// <summary>
/// از دو گرهِ تأییدشده به‌عنوان یکسان، گرهِ متعارف (canonical) را برمی‌گزیند. قاعده:
/// گره با شواهدِ بیشتر (provenance) می‌ماند؛ در تساوی گرهِ قدیمی‌تر؛ در تساوی باز گرهِ با
/// شناسهٔ کوچک‌تر. قطعی است تا نتیجهٔ ادغام مستقل از ترتیبِ پردازش باشد.
/// </summary>
public static class GraphCanonicalSelector
{
    public static (GraphNode Canonical, GraphNode Duplicate) Select(
        GraphNode first,
        int firstProvenance,
        GraphNode second,
        int secondProvenance)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        return FirstIsCanonical(first, firstProvenance, second, secondProvenance)
            ? (first, second)
            : (second, first);
    }

    private static bool FirstIsCanonical(
        GraphNode first,
        int firstProvenance,
        GraphNode second,
        int secondProvenance)
    {
        if (firstProvenance != secondProvenance)
        {
            return firstProvenance > secondProvenance;
        }

        if (first.CreatedAt != second.CreatedAt)
        {
            return first.CreatedAt < second.CreatedAt;
        }

        return first.Id.CompareTo(second.Id) <= 0;
    }
}
