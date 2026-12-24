namespace Maf.Agent.Api.Ingestion.Domain;

/// <summary>نوعِ عملیاتی که مرحله‌ها در پایپلاین انجام می‌دهند.</summary>
public enum IngestionOperation
{
    /// <summary>جریانِ «آپلود تا گراف».</summary>
    Ingest,

    /// <summary>جریانِ حذفِ سند (پاک‌سازیِ گراف + حذفِ منطقیِ سند).</summary>
    Delete,
}

/// <summary>وضعیتِ اجرای یک مرحله برای یک سند.</summary>
public enum IngestionStageStatus
{
    /// <summary>مرحله شروع شده و هنوز تمام نشده (اگر روی این بماند یعنی crash).</summary>
    Running,

    /// <summary>مرحله کارِ واقعی انجام داد و با موفقیت تمام شد.</summary>
    Completed,

    /// <summary>مرحله no-op بود (کارش قبلاً انجام شده بود یا موضوعیت نداشت).</summary>
    Skipped,

    /// <summary>مرحله با خطا شکست خورد.</summary>
    Failed,
}

/// <summary>
/// یک رکوردِ audit برای اجرای یک مرحلهٔ ingestion روی یک سند: نشان می‌دهد هر سند تا کدام
/// مرحله پیش رفته، چه نتیجه‌ای گرفته و چقدر طول کشیده. به‌ازای هر اجرای هر مرحله یک رکورد
/// (append-only) ساخته می‌شود که ابتدا <see cref="IngestionStageStatus.Running"/> است و در
/// پایان به Completed/Skipped/Failed می‌رسد؛ پس اگر فرآیند وسطِ مرحله بمیرد، رکورد روی
/// Running می‌ماند و محلِ توقف مشخص است.
/// </summary>
public sealed class IngestionStageRun
{
    public const int MaxStageNameLength = 128;
    public const int MaxErrorLength = 2048;

    private IngestionStageRun()
    {
    }

    private IngestionStageRun(
        Guid id,
        Guid documentId,
        IngestionOperation operation,
        string stageName,
        int order,
        int attempt,
        DateTimeOffset startedAt)
    {
        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("A document identifier is required.", nameof(documentId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(stageName);
        ArgumentOutOfRangeException.ThrowIfLessThan(attempt, 1);

        Id = id;
        DocumentId = documentId;
        Operation = operation;
        StageName = stageName.Length > MaxStageNameLength
            ? stageName[..MaxStageNameLength]
            : stageName;
        Order = order;
        Attempt = attempt;
        Status = IngestionStageStatus.Running;
        StartedAt = startedAt;
    }

    public Guid Id { get; private set; }
    public Guid DocumentId { get; private set; }

    /// <summary>عملیاتی که این اجرا به آن تعلق دارد (ingest یا delete).</summary>
    public IngestionOperation Operation { get; private set; }

    public string StageName { get; private set; } = null!;
    public int Order { get; private set; }

    /// <summary>شمارهٔ تلاش برای این مرحله روی این سند (برای دیدنِ retryها).</summary>
    public int Attempt { get; private set; }

    public IngestionStageStatus Status { get; private set; }
    public DateTimeOffset StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public long? DurationMs { get; private set; }
    public string? Error { get; private set; }

    public static IngestionStageRun Start(
        Guid documentId,
        IngestionOperation operation,
        string stageName,
        int order,
        int attempt,
        DateTimeOffset startedAt) =>
        new(Guid.NewGuid(), documentId, operation, stageName, order, attempt, startedAt);

    /// <summary>مرحله را به‌عنوان تمام‌شده (یا رد‌شده) می‌بندد.</summary>
    public void Finish(bool skipped, DateTimeOffset completedAt)
    {
        EnsureRunning();
        Status = skipped ? IngestionStageStatus.Skipped : IngestionStageStatus.Completed;
        CompletedAt = completedAt;
        DurationMs = ComputeDuration(completedAt);
    }

    public void Fail(string error, DateTimeOffset completedAt)
    {
        EnsureRunning();
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        Status = IngestionStageStatus.Failed;
        Error = error.Length > MaxErrorLength ? error[..MaxErrorLength] : error;
        CompletedAt = completedAt;
        DurationMs = ComputeDuration(completedAt);
    }

    private long ComputeDuration(DateTimeOffset completedAt) =>
        Math.Max(0, (long)(completedAt - StartedAt).TotalMilliseconds);

    private void EnsureRunning()
    {
        if (Status != IngestionStageStatus.Running)
        {
            throw new InvalidOperationException(
                $"A stage run in '{Status}' state is already finished.");
        }
    }
}
