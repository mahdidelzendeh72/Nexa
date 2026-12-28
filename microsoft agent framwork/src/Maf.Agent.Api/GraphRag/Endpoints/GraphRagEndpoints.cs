using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.Ingestion.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Neo4j.Driver;

namespace Maf.Agent.Api.GraphRag.Endpoints;

public static class GraphRagEndpoints
{
    public static IEndpointRouteBuilder MapGraphRagEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints
            .MapGroup("/api/graph")
            .WithTags("GraphRag");

        group.MapGet("/", GetGraphAsync)
            .RequireAuthorization(GraphRagPolicies.Read);
        group.MapGet("/sync/status", GetSyncStatusAsync)
            .RequireAuthorization(GraphRagPolicies.Read);
        group.MapGet("/health", GetHealthAsync)
            .RequireAuthorization(GraphRagPolicies.Read);
        group.MapPost("/ingest/{documentId:guid}", EnqueueIngestionAsync)
            .RequireAuthorization(GraphRagPolicies.Manage);
        group.MapGet("/ingest/{documentId:guid}", GetIngestionStatusAsync)
            .RequireAuthorization(GraphRagPolicies.Read);

        return endpoints;
    }

    /// <summary>
    /// نمای گرافِ فعال (گره‌های غیرِ merged + یال‌های بینشان + جامعه‌ها) برای نمایش در
    /// فرانت. کلِ گراف یک‌جا برمی‌گردد (برای مقیاسِ فعلی کافی است؛ صفحه‌بندی بعداً).
    /// </summary>
    private static async Task<IResult> GetGraphAsync(
        ApplicationDbContext dbContext,
        CancellationToken cancellationToken)
    {
        List<GraphNode> nodes = await dbContext.GraphNodes
            .AsNoTracking()
            .Where(node => node.MergedIntoId == null)
            .ToListAsync(cancellationToken);
        List<GraphEdge> edges = await dbContext.GraphEdges
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        List<GraphCommunity> communities = await dbContext.GraphCommunities
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return Results.Ok(GraphSnapshotProjector.Project(nodes, edges, communities));
    }

    /// <summary>یک سند را به‌صورتِ دستی برای استخراجِ گراف در صف می‌گذارد.</summary>
    private static async Task<IResult> EnqueueIngestionAsync(
        Guid documentId,
        ApplicationDbContext dbContext,
        IIngestionQueue queue,
        CancellationToken cancellationToken)
    {
        bool exists = await dbContext.KnowledgeDocuments
            .AnyAsync(document => document.Id == documentId, cancellationToken);
        if (!exists)
        {
            return Results.NotFound();
        }

        await queue.EnqueueAsync(documentId, cancellationToken);
        return Results.Accepted($"/api/graph/ingest/{documentId}");
    }

    /// <summary>وضعیتِ استخراجِ گرافِ یک سند.</summary>
    private static async Task<IResult> GetIngestionStatusAsync(
        Guid documentId,
        ApplicationDbContext dbContext,
        CancellationToken cancellationToken)
    {
        GraphIngestionStatusDto? status = await dbContext.GraphDocumentIngestions
            .AsNoTracking()
            .Where(ingestion => ingestion.DocumentId == documentId)
            .Select(ingestion => new GraphIngestionStatusDto(
                ingestion.DocumentId,
                ingestion.Status.ToString(),
                ingestion.NodeCount,
                ingestion.EdgeCount,
                ingestion.TokenUsage,
                ingestion.CompletedAt,
                ingestion.Error))
            .SingleOrDefaultAsync(cancellationToken);

        return status is null ? Results.NotFound() : Results.Ok(status);
    }

    /// <summary>بررسیِ اتصال به Neo4j (سمتِ خواندنِ گراف).</summary>
    private static async Task<IResult> GetHealthAsync(
        IDriver driver,
        IOptions<GraphRagNeo4jOptions> options,
        CancellationToken cancellationToken)
    {
        try
        {
            await driver.VerifyConnectivityAsync();
            return Results.Ok(new
            {
                neo4j = "Healthy",
                database = options.Value.Database,
            });
        }
        catch (Neo4jException exception)
        {
            return Results.Ok(new { neo4j = "Unavailable", error = exception.Message });
        }
        catch (Exception exception)
            when (exception is InvalidOperationException or IOException)
        {
            return Results.Ok(new { neo4j = "Unavailable", error = exception.Message });
        }
    }

    /// <summary>
    /// وضعیتِ backlog سینک به Neo4j: تعداد رکوردهای در انتظار/شکست‌خورده و زمانِ
    /// قدیمی‌ترین رکوردِ در انتظار. UI از این برای نشانگر «در حال سینک…» استفاده می‌کند.
    /// </summary>
    private static async Task<IResult> GetSyncStatusAsync(
        ApplicationDbContext dbContext,
        CancellationToken cancellationToken)
    {
        int pending = await dbContext.GraphSyncOutbox
            .CountAsync(entry => entry.Status == GraphSyncStatus.Pending, cancellationToken);
        int failed = await dbContext.GraphSyncOutbox
            .CountAsync(entry => entry.Status == GraphSyncStatus.Failed, cancellationToken);

        DateTimeOffset? oldestPendingAt = await dbContext.GraphSyncOutbox
            .Where(entry => entry.Status == GraphSyncStatus.Pending)
            .OrderBy(entry => entry.Id)
            .Select(entry => (DateTimeOffset?)entry.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        return Results.Ok(new GraphSyncStatusDto(
            pending,
            failed,
            IsSyncing: pending > 0,
            oldestPendingAt));
    }

    private sealed record GraphSyncStatusDto(
        int Pending,
        int Failed,
        bool IsSyncing,
        DateTimeOffset? OldestPendingAt);

    private sealed record GraphIngestionStatusDto(
        Guid DocumentId,
        string Status,
        int NodeCount,
        int EdgeCount,
        long TokenUsage,
        DateTimeOffset? CompletedAt,
        string? Error);
}
