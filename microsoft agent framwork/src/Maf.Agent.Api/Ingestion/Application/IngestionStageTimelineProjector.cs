using Maf.Agent.Api.Ingestion.Domain;

namespace Maf.Agent.Api.Ingestion.Application;

/// <summary>
/// رکوردهای append-onlyِ <see cref="IngestionStageRun"/> را به یک تایم‌لاینِ تخت برای یک
/// سند تبدیل می‌کند: برای هر مرحله فقط آخرین تلاش (بیشترین <see cref="IngestionStageRun.Attempt"/>)
/// نگه داشته می‌شود و خروجی بر <see cref="IngestionStageRun.Order"/> مرتب می‌شود. فقط مرحله‌های
/// عملیاتِ خواسته‌شده (پیش‌فرض ingest) لحاظ می‌شوند. منطقِ خالص و قابلِ‌تست.
/// </summary>
public static class IngestionStageTimelineProjector
{
    public static DocumentStageTimelineView Project(
        Guid documentId,
        IReadOnlyList<IngestionStageRun> runs,
        IngestionOperation operation)
    {
        ArgumentNullException.ThrowIfNull(runs);

        List<StageRunView> stages =
        [
            .. runs
                .Where(run => run.Operation == operation)
                .GroupBy(run => run.Order)
                .Select(group => group.OrderByDescending(run => run.Attempt).First())
                .OrderBy(run => run.Order)
                .Select(run => new StageRunView(
                    run.StageName,
                    run.Order,
                    run.Attempt,
                    run.Status.ToString(),
                    run.StartedAt,
                    run.CompletedAt,
                    run.DurationMs,
                    run.Error)),
        ];

        return new DocumentStageTimelineView(documentId, stages);
    }
}
