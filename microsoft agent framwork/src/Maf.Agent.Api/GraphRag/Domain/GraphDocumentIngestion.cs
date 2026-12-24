namespace Maf.Agent.Api.GraphRag.Domain;

/// <summary>وضعیتِ استخراجِ گراف برای یک سند.</summary>
public enum GraphIngestionStatus
{
    Pending,
    Processing,
    Completed,
    Failed,
}

/// <summary>
/// وضعیتِ استخراجِ گرافِ دانش برای یک سندِ Knowledge (یک رکورد به‌ازای هر سند).
/// <see cref="ContentHash"/> برای تشخیصِ تغییرِ محتوا و باز-استخراج در فازِ بعد است.
/// </summary>
public sealed class GraphDocumentIngestion
{
    private GraphDocumentIngestion()
    {
    }

    private GraphDocumentIngestion(Guid documentId, DateTimeOffset createdAt)
    {
        if (documentId == Guid.Empty)
        {
            throw new ArgumentException("A document identifier is required.", nameof(documentId));
        }

        DocumentId = documentId;
        Status = GraphIngestionStatus.Pending;
        CreatedAt = createdAt;
        UpdatedAt = createdAt;
    }

    /// <summary>کلیدِ اصلی؛ همان شناسهٔ سندِ Knowledge.</summary>
    public Guid DocumentId { get; private set; }

    public GraphIngestionStatus Status { get; private set; }

    /// <summary>hashِ محتوایی که آخرین بار با موفقیت استخراج شد (برای تشخیصِ تغییر).</summary>
    public string? ContentHash { get; private set; }

    public long TokenUsage { get; private set; }
    public int NodeCount { get; private set; }
    public int EdgeCount { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? StartedAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    public string? Error { get; private set; }

    public static GraphDocumentIngestion Create(Guid documentId, DateTimeOffset createdAt) =>
        new(documentId, createdAt);

    /// <summary>
    /// استخراج را شروع (یا دوباره شروع) می‌کند. شروعِ دوباره از حالتِ <c>Processing</c> هم
    /// مجاز است تا یک اجرای نیمه‌تمام (crash) قابلِ ترمیم باشد؛ چون داده‌های گراف تنها در
    /// یک ذخیرهٔ اتمیِ پایانی commit می‌شوند، یک اجرای ناتمام هیچ داده‌ای جا نگذاشته است.
    /// </summary>
    public void StartProcessing(DateTimeOffset startedAt)
    {
        Status = GraphIngestionStatus.Processing;
        StartedAt = startedAt;
        CompletedAt = null;
        Error = null;
        UpdatedAt = startedAt;
    }

    public void Complete(
        string contentHash,
        long tokenUsage,
        int nodeCount,
        int edgeCount,
        DateTimeOffset completedAt)
    {
        EnsureProcessing();
        ArgumentException.ThrowIfNullOrWhiteSpace(contentHash);
        ArgumentOutOfRangeException.ThrowIfNegative(tokenUsage);
        ArgumentOutOfRangeException.ThrowIfNegative(nodeCount);
        ArgumentOutOfRangeException.ThrowIfNegative(edgeCount);

        Status = GraphIngestionStatus.Completed;
        ContentHash = contentHash;
        TokenUsage = tokenUsage;
        NodeCount = nodeCount;
        EdgeCount = edgeCount;
        CompletedAt = completedAt;
        Error = null;
        UpdatedAt = completedAt;
    }

    public void Fail(string error, DateTimeOffset failedAt)
    {
        EnsureProcessing();
        ArgumentException.ThrowIfNullOrWhiteSpace(error);

        Status = GraphIngestionStatus.Failed;
        Error = error;
        CompletedAt = failedAt;
        UpdatedAt = failedAt;
    }

    /// <summary>یک سندِ تکمیل‌شده یا شکست‌خورده را برای استخراجِ دوباره در صف قرار می‌دهد.</summary>
    public void ScheduleRetry(DateTimeOffset occurredAt)
    {
        if (Status == GraphIngestionStatus.Processing)
        {
            throw new InvalidOperationException(
                "A document that is currently processing cannot be queued again.");
        }

        Status = GraphIngestionStatus.Pending;
        StartedAt = null;
        CompletedAt = null;
        Error = null;
        UpdatedAt = occurredAt;
    }

    private void EnsureProcessing()
    {
        if (Status != GraphIngestionStatus.Processing)
        {
            throw new InvalidOperationException(
                $"A document in '{Status}' state is not being processed.");
        }
    }
}
