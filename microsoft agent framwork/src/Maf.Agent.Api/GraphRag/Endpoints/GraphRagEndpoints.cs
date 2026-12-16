using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Microsoft.EntityFrameworkCore;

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

        return endpoints;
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
