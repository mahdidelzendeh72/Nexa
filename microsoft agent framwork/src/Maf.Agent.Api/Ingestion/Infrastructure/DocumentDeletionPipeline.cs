using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Ingestion.Domain;

namespace Maf.Agent.Api.Ingestion.Infrastructure;

/// <summary>
/// pipelineِ حذفِ سند: مرحله‌های <see cref="IDocumentDeletionStage"/> را از طریقِ runnerِ
/// مشترک به‌ترتیبِ Order اجرا می‌کند. برخلافِ ingest به‌صورتِ inline (در endpointِ DELETE)
/// فراخوانی می‌شود، نه از صفِ پس‌زمینه.
/// </summary>
public sealed class DocumentDeletionPipeline(
    IEnumerable<IDocumentDeletionStage> stages,
    StagePipelineRunner runner)
    : IDocumentDeletionPipeline
{
    private readonly IReadOnlyList<IPipelineStage> _stages = [.. stages];

    public Task<IngestionContext> RunAsync(
        Guid documentId,
        CancellationToken cancellationToken) =>
        runner.RunAsync(
            IngestionOperation.Delete,
            _stages,
            documentId,
            cancellationToken);
}
