using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Ingestion.Domain;

namespace Maf.Agent.Api.Ingestion.Infrastructure;

/// <summary>
/// مرحله‌های ثبت‌شده را به‌ترتیبِ <see cref="IIngestionStage.Order"/> اجرا می‌کند و
/// لاگِ هر مرحله را میزبانی می‌کند. خطاها منتشر می‌شوند تا Worker شکست را مدیریت کند.
/// </summary>
public sealed class IngestionPipeline(
    IEnumerable<IIngestionStage> stages,
    IIngestionProgressRecorder recorder,
    ILogger<IngestionPipeline> logger)
    : IIngestionPipeline
{
    private readonly IReadOnlyList<IIngestionStage> _stages =
        [.. stages.OrderBy(stage => stage.Order)];

    public async Task<IngestionContext> RunAsync(
        Guid documentId,
        CancellationToken cancellationToken)
    {
        IngestionContext context = new(documentId);
        foreach (IIngestionStage stage in _stages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string stageName = stage.GetType().Name;
            logger.LogDebug(
                "Ingestion stage {Stage} (order {Order}) running for document {DocumentId}.",
                stageName,
                stage.Order,
                documentId);

            Guid runId = await recorder.StartAsync(
                documentId,
                IngestionOperation.Ingest,
                stageName,
                stage.Order,
                cancellationToken);
            try
            {
                IngestionStageOutcome outcome =
                    await stage.ExecuteAsync(context, cancellationToken);
                await recorder.FinishAsync(runId, outcome, cancellationToken);
            }
            catch (Exception exception)
            {
                await recorder.FailAsync(runId, exception.Message, CancellationToken.None);
                throw;
            }
        }

        return context;
    }
}
