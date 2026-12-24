using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Ingestion.Domain;

namespace Maf.Agent.Api.Ingestion.Infrastructure;

/// <summary>
/// pipelineِ «آپلود تا گراف»: مرحله‌های <see cref="IIngestionStage"/> را از طریقِ runnerِ
/// مشترک به‌ترتیبِ Order اجرا می‌کند. خطاها منتشر می‌شوند تا Worker شکست را مدیریت کند.
/// </summary>
public sealed class IngestionPipeline(
    IEnumerable<IIngestionStage> stages,
    StagePipelineRunner runner)
    : IIngestionPipeline
{
    private readonly IReadOnlyList<IPipelineStage> _stages = [.. stages];

    public Task<IngestionContext> RunAsync(
        Guid documentId,
        CancellationToken cancellationToken) =>
        runner.RunAsync(
            IngestionOperation.Ingest,
            _stages,
            documentId,
            cancellationToken);
}
