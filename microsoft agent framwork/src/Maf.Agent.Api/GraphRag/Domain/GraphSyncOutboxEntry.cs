namespace Maf.Agent.Api.GraphRag.Domain;

/// <summary>
/// یک رکورد Outbox که در همان تراکنشِ نوشتنِ Postgres ایجاد می‌شود و تغییر را برای
/// سینک به Neo4j صف می‌کند. این همان «flag + صف» است؛ تعدادِ رکوردهای
/// <see cref="GraphSyncStatus.Pending"/> به‌عنوان backlog در UI نمایش داده می‌شود.
/// </summary>
public sealed class GraphSyncOutboxEntry
{
    private GraphSyncOutboxEntry()
    {
    }

    private GraphSyncOutboxEntry(
        GraphEntityKind entityKind,
        Guid entityId,
        GraphSyncOperation operation,
        string payload,
        int version,
        DateTimeOffset createdAt)
    {
        if (entityId == Guid.Empty)
        {
            throw new ArgumentException("An entity identifier is required.", nameof(entityId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(payload);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(version);

        EntityKind = entityKind;
        EntityId = entityId;
        Operation = operation;
        Payload = payload;
        Version = version;
        Status = GraphSyncStatus.Pending;
        AttemptCount = 0;
        CreatedAt = createdAt;
    }

    public long Id { get; private set; }
    public GraphEntityKind EntityKind { get; private set; }
    public Guid EntityId { get; private set; }
    public GraphSyncOperation Operation { get; private set; }

    /// <summary>بدنهٔ سریالایزشدهٔ تغییر (JSON) که Sync Worker روی Neo4j اعمال می‌کند.</summary>
    public string Payload { get; private set; } = null!;

    /// <summary>نسخهٔ موجودیت در لحظهٔ ثبت؛ برای حفظ ترتیبِ اعمال per-entity.</summary>
    public int Version { get; private set; }

    public GraphSyncStatus Status { get; private set; }
    public int AttemptCount { get; private set; }
    public string? Error { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ProcessedAt { get; private set; }

    public static GraphSyncOutboxEntry Enqueue(
        GraphEntityKind entityKind,
        Guid entityId,
        GraphSyncOperation operation,
        string payload,
        int version,
        DateTimeOffset createdAt) =>
        new(entityKind, entityId, operation, payload, version, createdAt);

    public void MarkSynced(DateTimeOffset processedAt)
    {
        EnsurePending();
        AttemptCount++;
        Status = GraphSyncStatus.Synced;
        ProcessedAt = processedAt;
        Error = null;
    }

    public void MarkFailed(string error, DateTimeOffset failedAt)
    {
        EnsurePending();
        ArgumentException.ThrowIfNullOrWhiteSpace(error);
        AttemptCount++;
        Status = GraphSyncStatus.Failed;
        ProcessedAt = failedAt;
        Error = error;
    }

    /// <summary>یک رکوردِ شکست‌خورده را برای تلاش دوبارهٔ Worker به حالت در انتظار برمی‌گرداند.</summary>
    public void Reschedule()
    {
        if (Status != GraphSyncStatus.Failed)
        {
            throw new InvalidOperationException(
                "Only a failed outbox entry can be rescheduled.");
        }

        Status = GraphSyncStatus.Pending;
        ProcessedAt = null;
        Error = null;
    }

    private void EnsurePending()
    {
        if (Status != GraphSyncStatus.Pending)
        {
            throw new InvalidOperationException(
                $"An outbox entry in '{Status}' state cannot transition.");
        }
    }
}
