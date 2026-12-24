using Maf.Agent.Api.Data;
using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Ingestion.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.Ingestion.Infrastructure;

/// <summary>
/// پیشرفتِ مرحله‌ها را در جدولِ <c>IngestionStageRuns</c> ثبت می‌کند. هر فراخوانی یک
/// <see cref="ApplicationDbContext"/>ِ تازه در یک scopeِ مستقل می‌سازد تا این نوشتن‌ها
/// از تراکنش‌ها و <c>ChangeTracker.Clear</c>ی که خودِ مرحله‌ها می‌زنند جدا و مصون بماند؛
/// در نتیجه رکوردِ پیشرفت حتی با شکست/rollbackِ مرحله هم پایدار می‌ماند.
/// </summary>
public sealed class IngestionProgressRecorder(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider)
    : IIngestionProgressRecorder
{
    public async Task<Guid> StartAsync(
        Guid documentId,
        IngestionOperation operation,
        string stageName,
        int order,
        CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        ApplicationDbContext dbContext =
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        int attempt = await dbContext.IngestionStageRuns
            .CountAsync(
                run => run.DocumentId == documentId
                    && run.Operation == operation
                    && run.StageName == stageName,
                cancellationToken) + 1;

        IngestionStageRun run = IngestionStageRun.Start(
            documentId,
            operation,
            stageName,
            order,
            attempt,
            timeProvider.GetUtcNow());
        dbContext.IngestionStageRuns.Add(run);
        await dbContext.SaveChangesAsync(cancellationToken);
        return run.Id;
    }

    public Task FinishAsync(
        Guid runId,
        IngestionStageOutcome outcome,
        CancellationToken cancellationToken) =>
        UpdateAsync(
            runId,
            run => run.Finish(outcome == IngestionStageOutcome.Skipped, timeProvider.GetUtcNow()),
            cancellationToken);

    public Task FailAsync(Guid runId, string error, CancellationToken cancellationToken) =>
        UpdateAsync(
            runId,
            run => run.Fail(error, timeProvider.GetUtcNow()),
            cancellationToken);

    private async Task UpdateAsync(
        Guid runId,
        Action<IngestionStageRun> mutate,
        CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        ApplicationDbContext dbContext =
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        IngestionStageRun? run = await dbContext.IngestionStageRuns
            .SingleOrDefaultAsync(item => item.Id == runId, cancellationToken);
        if (run is null)
        {
            return;
        }

        mutate(run);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
