using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Ingestion.Domain;

namespace Maf.Agent.Api.Ingestion.Infrastructure;

/// <summary>
/// منطقِ مشترکِ اجرای یک pipelineِ مرحله‌ای: مرحله‌ها را به‌ترتیبِ <see cref="IPipelineStage.Order"/>
/// اجرا می‌کند و پیشرفتِ هر مرحله را (با نوعِ عملیات) در audit ثبت می‌کند. خطاها منتشر
/// می‌شوند تا فراخواننده (worker یا endpoint) شکست را مدیریت کند. هم ingest و هم delete
/// از همین runner استفاده می‌کنند و فقط مجموعهٔ مرحله‌ها و <see cref="IngestionOperation"/>
/// فرق می‌کند.
/// </summary>
public sealed class StagePipelineRunner(
    IIngestionProgressRecorder recorder,
    ILogger<StagePipelineRunner> logger)
{
    public async Task<IngestionContext> RunAsync(
        IngestionOperation operation,
        IReadOnlyList<IPipelineStage> stages,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        IngestionContext context = new(documentId);
        foreach (IPipelineStage stage in stages.OrderBy(stage => stage.Order))
        {
            cancellationToken.ThrowIfCancellationRequested();
            string stageName = stage.GetType().Name;
            logger.LogDebug(
                "{Operation} stage {Stage} (order {Order}) running for document {DocumentId}.",
                operation,
                stageName,
                stage.Order,
                documentId);

            Guid runId = await recorder.StartAsync(
                documentId,
                operation,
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
