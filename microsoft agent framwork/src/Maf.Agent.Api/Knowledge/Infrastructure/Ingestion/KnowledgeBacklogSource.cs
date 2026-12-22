using Maf.Agent.Api.Data;
using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Knowledge.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>در startup، اسنادِ Pending/Processing را برای ازسرگیریِ پردازش برمی‌گرداند.</summary>
internal sealed class KnowledgeBacklogSource(ApplicationDbContext dbContext)
    : IIngestionBacklogSource
{
    public async Task<IReadOnlyCollection<Guid>> GetPendingDocumentIdsAsync(
        CancellationToken cancellationToken) =>
        await dbContext.KnowledgeDocuments
            .Where(document =>
                document.Status == KnowledgeDocumentStatus.Pending ||
                document.Status == KnowledgeDocumentStatus.Processing)
            .Select(document => document.Id)
            .ToArrayAsync(cancellationToken);
}
