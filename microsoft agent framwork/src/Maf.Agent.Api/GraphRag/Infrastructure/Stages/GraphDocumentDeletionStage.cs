using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.Ingestion.Application;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.GraphRag.Infrastructure.Stages;

/// <summary>
/// مرحلهٔ گراف در pipelineِ حذف: سهمِ سند را از گراف پاک می‌کند (گره/یال/منشأ) و رکوردِ
/// <see cref="GraphDocumentIngestion"/> را برمی‌دارد تا اگر همان سند دوباره بارگذاری شد،
/// گراف از نو استخراج شود.
/// </summary>
internal sealed class GraphDocumentDeletionStage(
    IGraphDocumentCleaner cleaner,
    ApplicationDbContext dbContext)
    : IDocumentDeletionStage
{
    public int Order => DeletionStageOrder.GraphCleanup;

    public async Task<IngestionStageOutcome> ExecuteAsync(
        IngestionContext context,
        CancellationToken cancellationToken)
    {
        Guid documentId = context.DocumentId;

        GraphDocumentIngestion? ingestion = await dbContext.GraphDocumentIngestions
            .SingleOrDefaultAsync(item => item.DocumentId == documentId, cancellationToken);

        await cleaner.CleanupAsync(documentId, cancellationToken);

        if (ingestion is null)
        {
            // سند هرگز وارد گراف نشده بود؛ چیزی برای حذف نیست.
            return IngestionStageOutcome.Skipped;
        }

        dbContext.GraphDocumentIngestions.Remove(ingestion);
        await dbContext.SaveChangesAsync(cancellationToken);
        return IngestionStageOutcome.Worked;
    }
}
