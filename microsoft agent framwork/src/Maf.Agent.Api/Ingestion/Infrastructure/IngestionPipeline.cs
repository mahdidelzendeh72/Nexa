using Maf.Agent.Api.Ingestion.Application;

namespace Maf.Agent.Api.Ingestion.Infrastructure;

/// <summary>
/// مرحله‌های ثبت‌شده را به‌ترتیبِ <see cref="IIngestionStage.Order"/> اجرا می‌کند و
/// لاگِ هر مرحله را میزبانی می‌کند. خطاها منتشر می‌شوند تا Worker شکست را مدیریت کند.
/// </summary>
public sealed class IngestionPipeline(
    IEnumerable<IIngestionStage> stages,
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
            logger.LogDebug(
                "Ingestion stage {Stage} (order {Order}) running for document {DocumentId}.",
                stage.GetType().Name,
                stage.Order,
                documentId);
            await stage.ExecuteAsync(context, cancellationToken);
        }

        return context;
    }
}
