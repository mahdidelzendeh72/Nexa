namespace Maf.Agent.Api.Knowledge.Application;

public sealed record KnowledgeUpload(
    string FileName,
    string ContentType,
    long Size,
    string CreatedByUserId,
    Stream Content);

public enum KnowledgeUploadOutcome
{
    /// <summary>سندِ تازه ایجاد شد.</summary>
    Created,

    /// <summary>سندی با همین هش از قبل وجود دارد و حذف‌نشده است؛ کاری انجام نشد.</summary>
    AlreadyExists,

    /// <summary>سندِ حذف‌شده با همین هش از حالتِ حذف خارج و دوباره صف شد.</summary>
    Restored,
}

public sealed record KnowledgeUploadResult(Guid DocumentId, KnowledgeUploadOutcome Outcome)
{
    public bool AlreadyExisted => Outcome == KnowledgeUploadOutcome.AlreadyExists;

    /// <summary>وقتی سند باید به صفِ پردازش برود (ایجادِ تازه یا بازگردانی).</summary>
    public bool ShouldProcess =>
        Outcome is KnowledgeUploadOutcome.Created or KnowledgeUploadOutcome.Restored;
}

public sealed class KnowledgeDocumentStream(
    Guid documentId,
    string fileName,
    string contentType,
    long size,
    Stream content,
    IAsyncDisposable owner)
    : IAsyncDisposable
{
    public Guid DocumentId { get; } = documentId;
    public string FileName { get; } = fileName;
    public string ContentType { get; } = contentType;
    public long Size { get; } = size;
    public Stream Content { get; } = content;

    public async ValueTask DisposeAsync()
    {
        await Content.DisposeAsync();
        await owner.DisposeAsync();
    }
}

public interface IKnowledgeDocumentStorage
{
    Task<KnowledgeUploadResult> SaveAsync(
        KnowledgeUpload upload,
        CancellationToken cancellationToken);

    Task<KnowledgeDocumentStream?> OpenReadAsync(
        Guid documentId,
        CancellationToken cancellationToken);
}
