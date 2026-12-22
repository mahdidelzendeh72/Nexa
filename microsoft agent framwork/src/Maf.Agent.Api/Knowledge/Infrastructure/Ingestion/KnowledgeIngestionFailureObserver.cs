using Maf.Agent.Api.Data;
using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Knowledge.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>
/// وقتی pipeline شکست می‌خورد و سند درحالِ پردازش است، سند و آخرین تلاش را Failed
/// می‌کند. اگر سند قبلاً آماده شده باشد (شکست در مرحله‌های گراف)، کاری نمی‌کند.
/// </summary>
internal sealed class KnowledgeIngestionFailureObserver(
    ApplicationDbContext dbContext,
    TimeProvider timeProvider)
    : IIngestionFailureObserver
{
    public async Task OnFailedAsync(
        Guid documentId,
        Exception exception,
        CancellationToken cancellationToken)
    {
        dbContext.ChangeTracker.Clear();

        KnowledgeDocument? document = await dbContext.KnowledgeDocuments
            .SingleOrDefaultAsync(item => item.Id == documentId, cancellationToken);
        if (document is null || document.Status != KnowledgeDocumentStatus.Processing)
        {
            return;
        }

        DateTimeOffset failedAt = timeProvider.GetUtcNow();
        document.FailProcessing(exception.Message, failedAt);

        KnowledgeProcessingAttempt? attempt = await dbContext.KnowledgeProcessingAttempts
            .Where(item => item.DocumentId == documentId)
            .OrderByDescending(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (attempt is not null &&
            attempt.Stage is not (KnowledgeProcessingStage.Completed
                or KnowledgeProcessingStage.Failed))
        {
            attempt.Fail(exception, failedAt);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
