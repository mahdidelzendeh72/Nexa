using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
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

        group.MapGet("/sync/status", GetSyncStatusAsync)
            .RequireAuthorization(GraphRagPolicies.Read);
        group.MapGet("/health", GetHealthAsync)
            .RequireAuthorization(GraphRagPolicies.Read);

        return endpoints;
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
}
