using Maf.Agent.Api.Knowledge.Domain;

namespace Maf.Agent.Api.Tests;

public sealed class KnowledgeDomainTests
{
    [Fact]
    public void Document_controls_its_processing_lifecycle()
    {
        DateTimeOffset createdAt = DateTimeOffset.UtcNow;
        KnowledgeDocument document = CreateDocument(createdAt);

        document.StartProcessing(createdAt.AddMinutes(1));
        document.CompleteProcessing(
            chunkCount: 3,
            embeddingModel: null,
            createdAt.AddMinutes(2));

        Assert.Equal(
            KnowledgeDocumentStatus.ReadyWithoutEmbedding,
            document.Status);
        Assert.Equal(3, document.ChunkCount);
        Assert.Null(document.Error);
        Assert.NotNull(document.CompletedAt);
    }

    [Fact]
    public void Document_rejects_completion_before_processing()
    {
        KnowledgeDocument document = CreateDocument(DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(() =>
            document.CompleteProcessing(
                1,
                embeddingModel: null,
                DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Processing_attempt_enforces_stage_order()
    {
        KnowledgeProcessingAttempt attempt = KnowledgeProcessingAttempt.Start(
            Guid.NewGuid(),
            attemptNumber: 1,
            DateTimeOffset.UtcNow);

        Assert.Throws<InvalidOperationException>(attempt.BeginEmbedding);

        attempt.BeginChunking();
        attempt.BeginEmbedding();
        attempt.Complete(DateTimeOffset.UtcNow);

        Assert.Equal(KnowledgeProcessingStage.Completed, attempt.Stage);
    }

    [Fact]
    public void Document_marks_itself_deleted_idempotently()
    {
        DateTimeOffset createdAt = DateTimeOffset.UtcNow;
        KnowledgeDocument document = CreateDocument(createdAt);

        Assert.False(document.IsDeleted);

        DateTimeOffset deletedAt = createdAt.AddMinutes(5);
        document.MarkDeleted(deletedAt);

        Assert.True(document.IsDeleted);
        Assert.Equal(deletedAt, document.DeletedAt);

        // حذفِ دوباره نباید زمان را عوض کند.
        document.MarkDeleted(createdAt.AddMinutes(9));
        Assert.Equal(deletedAt, document.DeletedAt);
    }

    [Fact]
    public void Restore_clears_deletion_and_refreshes_file_metadata()
    {
        DateTimeOffset createdAt = DateTimeOffset.UtcNow;
        KnowledgeDocument document = CreateDocument(createdAt);
        document.MarkDeleted(createdAt.AddMinutes(1));

        document.Restore("renamed.pdf", "application/pdf");

        Assert.False(document.IsDeleted);
        Assert.Null(document.DeletedAt);
        Assert.Equal("renamed.pdf", document.FileName);
        Assert.Equal("application/pdf", document.ContentType);
    }

    private static KnowledgeDocument CreateDocument(DateTimeOffset createdAt) =>
        KnowledgeDocument.Create(
            Guid.NewGuid(),
            "knowledge.txt",
            "text/plain",
            size: 10,
            new string('a', 64),
            "user-id",
            createdAt);
}
