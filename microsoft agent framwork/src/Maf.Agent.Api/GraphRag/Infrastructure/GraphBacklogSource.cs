using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Knowledge.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// در startup، اسنادِ آماده‌ای که هنوز استخراجِ گرافِ موفق ندارند را برمی‌گرداند تا در
/// pipelineِ واحد دوباره صف شوند (مرحله‌های Knowledge برایشان no-op می‌شوند).
/// </summary>
internal sealed class GraphBacklogSource(ApplicationDbContext dbContext)
    : IIngestionBacklogSource
{
    public async Task<IReadOnlyCollection<Guid>> GetPendingDocumentIdsAsync(
        CancellationToken cancellationToken) =>
        await dbContext.KnowledgeDocuments
            .Where(document =>
                document.Status == KnowledgeDocumentStatus.Ready ||
                document.Status == KnowledgeDocumentStatus.ReadyWithoutEmbedding)
            .Where(document => !dbContext.GraphDocumentIngestions.Any(ingestion =>
                ingestion.DocumentId == document.Id &&
                ingestion.Status == GraphIngestionStatus.Completed))
            .Select(document => document.Id)
            .ToArrayAsync(cancellationToken);
}
