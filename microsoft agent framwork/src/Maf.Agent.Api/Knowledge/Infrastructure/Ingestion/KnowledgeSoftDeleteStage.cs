using Maf.Agent.Api.Data;
using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Knowledge.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>
/// مرحلهٔ Knowledge در pipelineِ حذف: سند را به‌صورتِ منطقی حذف می‌کند
/// (<c>DeletedAt</c> ست می‌شود). داده‌های وابسته (chunk/embedding/attempt/content)
/// باقی می‌مانند و فقط با فیلترِ سراسری از دید و بازیابی پنهان می‌شوند.
/// </summary>
internal sealed class KnowledgeSoftDeleteStage(
    ApplicationDbContext dbContext,
    TimeProvider timeProvider)
    : IDocumentDeletionStage
{
    public int Order => DeletionStageOrder.KnowledgeSoftDelete;

    public async Task<IngestionStageOutcome> ExecuteAsync(
        IngestionContext context,
        CancellationToken cancellationToken)
    {
        KnowledgeDocument? document = await dbContext.KnowledgeDocuments
            .IgnoreQueryFilters()
            .SingleOrDefaultAsync(item => item.Id == context.DocumentId, cancellationToken);
        if (document is null || document.IsDeleted)
        {
            return IngestionStageOutcome.Skipped;
        }

        document.MarkDeleted(timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
        return IngestionStageOutcome.Worked;
    }
}
