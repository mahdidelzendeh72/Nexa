using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// رکوردهای Outbox را به‌ترتیبِ <c>Id</c> (FIFO) poll می‌کند و اسنپ‌شات هرکدام را روی
/// Neo4j اعمال می‌کند. پیش از هر چرخه، رکوردهای شکست‌خوردهٔ زیرِ سقفِ تلاش و گذشته از
/// <see cref="GraphSyncOptions.RetryDelay"/> را دوباره زمان‌بندی می‌کند (reconciliation
/// سبک). اعمال‌ها idempotent و با گاردِ نسخه‌اند؛ پس reprocess بی‌خطر است.
/// </summary>
public sealed class GraphSyncWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<GraphSyncOptions> options,
    TimeProvider timeProvider,
    ILogger<GraphSyncWorker> logger)
    : BackgroundService
{
    private readonly GraphSyncOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(_options.PollInterval);
        do
        {
            try
            {
                await RescheduleFailedAsync(stoppingToken);
                await DrainPendingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "The graph sync cycle failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RescheduleFailedAsync(CancellationToken cancellationToken)
    {
        DateTimeOffset threshold = timeProvider.GetUtcNow() - _options.RetryDelay;

        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        ApplicationDbContext dbContext =
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        List<GraphSyncOutboxEntry> retryable = await dbContext.GraphSyncOutbox
            .Where(entry =>
                entry.Status == GraphSyncStatus.Failed
                && entry.AttemptCount < _options.MaxAttempts
                && entry.ProcessedAt != null
                && entry.ProcessedAt <= threshold)
            .OrderBy(entry => entry.Id)
            .Take(_options.BatchSize)
            .ToListAsync(cancellationToken);

        if (retryable.Count == 0)
        {
            return;
        }

        foreach (GraphSyncOutboxEntry entry in retryable)
        {
            entry.Reschedule();
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task DrainPendingAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        ApplicationDbContext dbContext =
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        IGraphProjectionWriter writer =
            scope.ServiceProvider.GetRequiredService<IGraphProjectionWriter>();

        List<GraphSyncOutboxEntry> pending = await dbContext.GraphSyncOutbox
            .Where(entry => entry.Status == GraphSyncStatus.Pending)
            .OrderBy(entry => entry.Id)
            .Take(_options.BatchSize)
            .ToListAsync(cancellationToken);

        if (pending.Count == 0)
        {
            return;
        }

        foreach (GraphSyncOutboxEntry entry in pending)
        {
            try
            {
                await ApplyAsync(writer, entry, cancellationToken);
                entry.MarkSynced(timeProvider.GetUtcNow());
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(
                    exception,
                    "Failed to sync outbox entry {OutboxId} ({EntityKind}/{Operation}).",
                    entry.Id,
                    entry.EntityKind,
                    entry.Operation);
                entry.MarkFailed(exception.Message, timeProvider.GetUtcNow());
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static Task ApplyAsync(
        IGraphProjectionWriter writer,
        GraphSyncOutboxEntry entry,
        CancellationToken cancellationToken) =>
        entry.EntityKind switch
        {
            GraphEntityKind.Node => entry.Operation == GraphSyncOperation.Delete
                ? writer.DeleteNodeAsync(entry.EntityId, cancellationToken)
                : writer.UpsertNodeAsync(
                    GraphSyncPayloadSerializer.DeserializeNode(entry.Payload),
                    cancellationToken),
            GraphEntityKind.Edge => entry.Operation == GraphSyncOperation.Delete
                ? writer.DeleteEdgeAsync(entry.EntityId, cancellationToken)
                : writer.UpsertEdgeAsync(
                    GraphSyncPayloadSerializer.DeserializeEdge(entry.Payload),
                    cancellationToken),
            GraphEntityKind.Community => entry.Operation == GraphSyncOperation.Delete
                ? writer.DeleteCommunityAsync(entry.EntityId, cancellationToken)
                : writer.UpsertCommunityAsync(
                    GraphSyncPayloadSerializer.DeserializeCommunity(entry.Payload),
                    cancellationToken),
            _ => throw new InvalidOperationException(
                $"Unknown graph entity kind '{entry.EntityKind}'."),
        };
}
