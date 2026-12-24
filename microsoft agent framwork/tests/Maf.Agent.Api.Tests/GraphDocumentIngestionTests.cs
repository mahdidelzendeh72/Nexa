using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.Tests;

public sealed class GraphDocumentIngestionTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public void Start_processing_can_restart_a_stuck_processing_run()
    {
        GraphDocumentIngestion ingestion = GraphDocumentIngestion.Create(Guid.NewGuid(), Now);
        ingestion.StartProcessing(Now);

        DateTimeOffset restartedAt = Now.AddMinutes(5);
        ingestion.StartProcessing(restartedAt);

        Assert.Equal(GraphIngestionStatus.Processing, ingestion.Status);
        Assert.Equal(restartedAt, ingestion.StartedAt);
        Assert.Null(ingestion.CompletedAt);
        Assert.Null(ingestion.Error);
    }

    [Fact]
    public void Start_processing_can_restart_a_failed_run()
    {
        GraphDocumentIngestion ingestion = GraphDocumentIngestion.Create(Guid.NewGuid(), Now);
        ingestion.StartProcessing(Now);
        ingestion.Fail("boom", Now.AddSeconds(1));

        ingestion.StartProcessing(Now.AddMinutes(1));

        Assert.Equal(GraphIngestionStatus.Processing, ingestion.Status);
        Assert.Null(ingestion.Error);
    }

    [Fact]
    public void Complete_records_the_content_hash_and_counts()
    {
        GraphDocumentIngestion ingestion = GraphDocumentIngestion.Create(Guid.NewGuid(), Now);
        ingestion.StartProcessing(Now);

        ingestion.Complete("hash-abc", 1500, 12, 8, Now.AddMinutes(2));

        Assert.Equal(GraphIngestionStatus.Completed, ingestion.Status);
        Assert.Equal("hash-abc", ingestion.ContentHash);
        Assert.Equal(1500, ingestion.TokenUsage);
        Assert.Equal(12, ingestion.NodeCount);
        Assert.Equal(8, ingestion.EdgeCount);
        Assert.NotNull(ingestion.CompletedAt);
    }
}
