using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.GraphRag.Infrastructure.Stages;

/// <summary>
/// از دو گرهِ تأییدشده به‌عنوان یکسان، گرهِ متعارف (canonical) را برمی‌گزیند. قاعده
/// به‌ترتیبِ اولویت: گرهِ جاافتاده‌تر (که از قبل گره‌های بیشتری را در خود جذب کرده) می‌ماند
/// تا canonicalِ موجود به tombstone تنزل نکند؛ سپس گره با شواهدِ بیشتر (provenance)؛ در
/// تساوی گرهِ قدیمی‌تر؛ در تساوی باز گرهِ با شناسهٔ کوچک‌تر. قطعی است تا نتیجهٔ ادغام مستقل
/// از ترتیبِ پردازش باشد.
/// </summary>
public static class GraphCanonicalSelector
{
    public static (GraphNode Canonical, GraphNode Duplicate) Select(
        GraphNode first,
        int firstDependents,
        int firstProvenance,
        GraphNode second,
        int secondDependents,
        int secondProvenance)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        return FirstIsCanonical(
            first,
            firstDependents,
            firstProvenance,
            second,
            secondDependents,
            secondProvenance)
            ? (first, second)
            : (second, first);
    }

    private static bool FirstIsCanonical(
        GraphNode first,
        int firstDependents,
        int firstProvenance,
        GraphNode second,
        int secondDependents,
        int secondProvenance)
    {
        if (firstDependents != secondDependents)
        {
            return firstDependents > secondDependents;
        }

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
