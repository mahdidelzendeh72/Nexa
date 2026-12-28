namespace Maf.Agent.Api.Ingestion.Application;

/// <summary>
/// وضعیتِ یک مرحله در تایم‌لاینِ یک سند: آخرین تلاشِ ثبت‌شده برای آن مرحله. فرانت از این
/// برای نشان‌دادنِ «چه مراحلی طی شد» و «الان کجای پایپلاین‌ایم» استفاده می‌کند.
/// </summary>
public sealed record StageRunView(
    string StageName,
    int Order,
    int Attempt,
    string Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? CompletedAt,
    long? DurationMs,
    string? Error);

/// <summary>تایم‌لاینِ مراحلِ یک سند (یک رکورد به‌ازای هر مرحله، مرتب بر <c>Order</c>).</summary>
public sealed record DocumentStageTimelineView(
    Guid DocumentId,
    IReadOnlyList<StageRunView> Stages);
