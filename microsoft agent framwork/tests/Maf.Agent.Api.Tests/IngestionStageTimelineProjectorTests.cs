using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Ingestion.Domain;

namespace Maf.Agent.Api.Tests;

public sealed class IngestionStageTimelineProjectorTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;
    private static readonly Guid Document = Guid.NewGuid();

    [Fact]
    public void Orders_stages_by_order_and_maps_status()
    {
        IngestionStageRun extract = Completed("ExtractText", 100);
        IngestionStageRun chunk = Completed("Chunk", 200);
        IngestionStageRun running = Running("GraphExtract", 500);

        DocumentStageTimelineView view = IngestionStageTimelineProjector.Project(
            Document,
            [running, extract, chunk],
            IngestionOperation.Ingest);

        Assert.Equal(
            ["ExtractText", "Chunk", "GraphExtract"],
            view.Stages.Select(stage => stage.StageName));
        Assert.Equal(nameof(IngestionStageStatus.Completed), view.Stages[0].Status);
        Assert.Equal(nameof(IngestionStageStatus.Running), view.Stages[2].Status);
    }

    [Fact]
    public void Keeps_only_the_latest_attempt_per_stage()
    {
        IngestionStageRun firstAttempt = Failed("GraphExtract", 500, attempt: 1);
        IngestionStageRun secondAttempt = Completed("GraphExtract", 500, attempt: 2);

        DocumentStageTimelineView view = IngestionStageTimelineProjector.Project(
            Document,
            [firstAttempt, secondAttempt],
            IngestionOperation.Ingest);

        StageRunView stage = Assert.Single(view.Stages);
        Assert.Equal(2, stage.Attempt);
        Assert.Equal(nameof(IngestionStageStatus.Completed), stage.Status);
    }

    [Fact]
    public void Excludes_runs_from_other_operations()
    {
        IngestionStageRun ingest = Completed("ExtractText", 100);
        IngestionStageRun delete = Start("ClearGraph", 100, IngestionOperation.Delete);

        DocumentStageTimelineView view = IngestionStageTimelineProjector.Project(
            Document,
            [ingest, delete],
            IngestionOperation.Ingest);

        Assert.Equal("ExtractText", Assert.Single(view.Stages).StageName);
    }

    [Fact]
    public void Surfaces_failure_error()
    {
        IngestionStageRun failed = Failed("GraphExtract", 500);

        DocumentStageTimelineView view = IngestionStageTimelineProjector.Project(
            Document,
            [failed],
            IngestionOperation.Ingest);

        Assert.Equal("boom", Assert.Single(view.Stages).Error);
    }

    private static IngestionStageRun Start(
        string stageName,
        int order,
        IngestionOperation operation = IngestionOperation.Ingest,
        int attempt = 1) =>
        IngestionStageRun.Start(Document, operation, stageName, order, attempt, Now);

    private static IngestionStageRun Running(string stageName, int order) =>
        Start(stageName, order);

    private static IngestionStageRun Completed(string stageName, int order, int attempt = 1)
    {
        IngestionStageRun run = Start(stageName, order, attempt: attempt);
        run.Finish(skipped: false, Now.AddSeconds(1));
        return run;
    }

    private static IngestionStageRun Failed(string stageName, int order, int attempt = 1)
    {
        IngestionStageRun run = Start(stageName, order, attempt: attempt);
        run.Fail("boom", Now.AddSeconds(1));
        return run;
    }
}
