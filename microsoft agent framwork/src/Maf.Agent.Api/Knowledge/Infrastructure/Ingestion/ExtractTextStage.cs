using Maf.Agent.Api.Data;
using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Knowledge.Application;
using Maf.Agent.Api.Knowledge.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.Knowledge.Infrastructure.Ingestion;

/// <summary>
/// مرحلهٔ اولِ Knowledge: سند را بارگذاری می‌کند، یک تلاشِ پردازش می‌سازد، سند را به
/// حالتِ Processing می‌برد و متنِ فایلِ اصلی را به بخش‌ها استخراج و فشرده ذخیره می‌کند.
/// اگر بخش‌ها از قبل ذخیره شده باشند (resume)، به‌جای استخراجِ دوباره آن‌ها را از DB
/// می‌خواند و skip می‌کند. اگر سند از قبل آماده (Ready) باشد یا وجود نداشته باشد، کاری
/// نمی‌کند تا مرحله‌های گراف اجرا شوند.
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
        Guid documentId = context.DocumentId;
        KnowledgeDocument? document = await dbContext.KnowledgeDocuments
            .SingleOrDefaultAsync(item => item.Id == documentId, cancellationToken);
        if (document is null ||
            document.Status is KnowledgeDocumentStatus.Ready or
                KnowledgeDocumentStatus.ReadyWithoutEmbedding)
        {
            return IngestionStageOutcome.Skipped;
        }

        int attemptNumber = await dbContext.KnowledgeProcessingAttempts
            .Where(attempt => attempt.DocumentId == documentId)
            .CountAsync(cancellationToken) + 1;
        DateTimeOffset startedAt = timeProvider.GetUtcNow();
        KnowledgeProcessingAttempt attempt =
            KnowledgeProcessingAttempt.Start(documentId, attemptNumber, startedAt);
        dbContext.KnowledgeProcessingAttempts.Add(attempt);
        document.StartProcessing(startedAt);
        await dbContext.SaveChangesAsync(cancellationToken);

        context.Set(new KnowledgeIngestionState(document, attempt));

        // آیا بخش‌ها از اجرای قبلی ذخیره شده‌اند؟ (فقط همین یک ستون خوانده می‌شود تا
        // blobِ فایلِ اصلی بارگذاری نشود.)
        byte[]? storedSections = await dbContext.KnowledgeDocumentContents
            .Where(content => content.DocumentId == documentId)
            .Select(content => content.ExtractedSections)
            .SingleOrDefaultAsync(cancellationToken);

        if (storedSections is { Length: > 0 })
        {
            context.Set(new ExtractedSectionSet(
                ExtractedSectionCodec.Decompress(storedSections)));
            return IngestionStageOutcome.Skipped;
        }

        IReadOnlyList<ExtractedSection> sections = await ExtractSectionsAsync(
            documentId,
            cancellationToken);

        byte[] compressed = ExtractedSectionCodec.Compress(sections);
        await dbContext.KnowledgeDocumentContents
            .Where(content => content.DocumentId == documentId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    content => content.ExtractedSections,
                    compressed),
                cancellationToken);

        context.Set(new ExtractedSectionSet(sections));
        return IngestionStageOutcome.Worked;
    }

    private async Task<IReadOnlyList<ExtractedSection>> ExtractSectionsAsync(
        Guid documentId,
        CancellationToken cancellationToken)
    {
        await using KnowledgeDocumentStream stored =
            await storage.OpenReadAsync(documentId, cancellationToken)
            ?? throw new InvalidOperationException("The original document is missing.");
        await using FileStream seekable =
            await CopyToSeekableTempFileAsync(stored.Content, cancellationToken);

        IDocumentTextExtractor extractor = extractors.FirstOrDefault(
            candidate => candidate.CanExtract(stored.FileName, stored.ContentType))
            ?? throw new NotSupportedException(
                $"The file type '{Path.GetExtension(stored.FileName)}' is not supported.");

        return await extractor.ExtractAsync(seekable, cancellationToken);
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
