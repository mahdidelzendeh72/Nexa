using Maf.Agent.Api.Ingestion.Application;

namespace Maf.Agent.Api.Ingestion.Infrastructure;

/// <summary>
/// workerِ واحدِ ingestion: شناسهٔ اسناد را از صف می‌خواند و pipelineِ «آپلود تا گراف»
/// را per-document اجرا می‌کند. در startup اسنادِ ناتمام را دوباره صف می‌کند و در صورتِ
/// شکست، observerهای شکست را خبر می‌دهد.
/// </summary>
public sealed class DocumentIngestionWorker(
    IIngestionQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<DocumentIngestionWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await EnqueueBacklogAsync(stoppingToken);

        await foreach (Guid documentId in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessAsync(documentId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(
                    exception,
                    "Unhandled ingestion error for document {DocumentId}.",
                    documentId);
            }
        }
    }

    private async Task EnqueueBacklogAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        IEnumerable<IIngestionBacklogSource> sources =
            scope.ServiceProvider.GetServices<IIngestionBacklogSource>();

        foreach (IIngestionBacklogSource source in sources)
        {
            IReadOnlyCollection<Guid> documentIds =
                await source.GetPendingDocumentIdsAsync(cancellationToken);
            foreach (Guid documentId in documentIds)
            {
                await queue.EnqueueAsync(documentId, cancellationToken);
            }
        }
    }

    private async Task ProcessAsync(Guid documentId, CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        IIngestionPipeline pipeline =
            scope.ServiceProvider.GetRequiredService<IIngestionPipeline>();

        try
        {
            await pipeline.RunAsync(documentId, cancellationToken);
        }
        catch (Exception exception) when (
            exception is not OperationCanceledException ||
            !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                exception,
                "Ingestion failed for document {DocumentId}.",
                documentId);

            foreach (IIngestionFailureObserver observer in
                scope.ServiceProvider.GetServices<IIngestionFailureObserver>())
            {
                try
                {
                    await observer.OnFailedAsync(documentId, exception, cancellationToken);
                }
                catch (Exception observerException)
                {
                    logger.LogError(
                        observerException,
                        "An ingestion failure observer threw for document {DocumentId}.",
                        documentId);
                }
            }
        }
    }
}
