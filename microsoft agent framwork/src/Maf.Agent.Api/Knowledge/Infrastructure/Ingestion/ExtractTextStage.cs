using Maf.Agent.Api.Data;
using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Knowledge.Application;
using Maf.Agent.Api.Knowledge.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>
/// مرحلهٔ اولِ Knowledge: سند را بارگذاری می‌کند، یک تلاشِ پردازش می‌سازد، سند را به
/// حالتِ Processing می‌برد و متنِ فایلِ اصلی را به بخش‌ها استخراج می‌کند. اگر سند از
/// قبل آماده (Ready) باشد یا وجود نداشته باشد، کاری نمی‌کند تا مرحله‌های گراف اجرا شوند.
/// </summary>
internal sealed class ExtractTextStage(
    ApplicationDbContext dbContext,
    IKnowledgeDocumentStorage storage,
    IEnumerable<IDocumentTextExtractor> extractors,
    TimeProvider timeProvider)
    : IIngestionStage
{
    public int Order => IngestionStageOrder.ExtractText;

    public async Task<IngestionStageOutcome> ExecuteAsync(
        IngestionContext context,
        CancellationToken cancellationToken)
    {
        KnowledgeDocument? document = await dbContext.KnowledgeDocuments
            .SingleOrDefaultAsync(item => item.Id == context.DocumentId, cancellationToken);
        if (document is null ||
            document.Status is KnowledgeDocumentStatus.Ready or
                KnowledgeDocumentStatus.ReadyWithoutEmbedding)
        {
            return IngestionStageOutcome.Skipped;
        }

        int attemptNumber = await dbContext.KnowledgeProcessingAttempts
            .Where(attempt => attempt.DocumentId == context.DocumentId)
            .CountAsync(cancellationToken) + 1;
        DateTimeOffset startedAt = timeProvider.GetUtcNow();
        KnowledgeProcessingAttempt attempt =
            KnowledgeProcessingAttempt.Start(context.DocumentId, attemptNumber, startedAt);
        dbContext.KnowledgeProcessingAttempts.Add(attempt);
        document.StartProcessing(startedAt);
        await dbContext.SaveChangesAsync(cancellationToken);

        await using KnowledgeDocumentStream stored =
            await storage.OpenReadAsync(context.DocumentId, cancellationToken)
            ?? throw new InvalidOperationException("The original document is missing.");
        await using FileStream seekable =
            await CopyToSeekableTempFileAsync(stored.Content, cancellationToken);

        IDocumentTextExtractor extractor = extractors.FirstOrDefault(
            candidate => candidate.CanExtract(stored.FileName, stored.ContentType))
            ?? throw new NotSupportedException(
                $"The file type '{Path.GetExtension(stored.FileName)}' is not supported.");

        IReadOnlyList<ExtractedSection> sections =
            await extractor.ExtractAsync(seekable, cancellationToken);

        context.Set(new KnowledgeIngestionState(document, attempt));
        context.Set(new ExtractedSectionSet(sections));
        return IngestionStageOutcome.Worked;
    }

    private static async Task<FileStream> CopyToSeekableTempFileAsync(
        Stream source,
        CancellationToken cancellationToken)
    {
        string tempPath = Path.GetTempFileName();
        FileStream target = new(
            tempPath,
            FileMode.Create,
            FileAccess.ReadWrite,
            FileShare.None,
            bufferSize: 81920,
            FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        try
        {
            await source.CopyToAsync(target, cancellationToken);
            target.Position = 0;
            return target;
        }
        catch
        {
            await target.DisposeAsync();
            throw;
        }
    }
}
