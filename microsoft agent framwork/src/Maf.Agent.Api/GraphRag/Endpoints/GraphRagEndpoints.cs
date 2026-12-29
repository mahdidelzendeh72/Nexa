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

        group.MapGet("", GetGraphAsync)
            .RequireAuthorization(GraphRagPolicies.Read);
        group.MapGet("/nodes/{nodeId:guid}", GetNodeAsync)
            .RequireAuthorization(GraphRagPolicies.Read);
        group.MapGet("/edges/{edgeId:guid}", GetEdgeAsync)
            .RequireAuthorization(GraphRagPolicies.Read);
        group.MapGet("/communities/{communityId:guid}", GetCommunityAsync)
            .RequireAuthorization(GraphRagPolicies.Read);
        group.MapPost("/search", SearchAsync)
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

    /// <summary>جزئیاتِ یک گره: برچسب/نوع/confidence، نام‌های مستعار، و شاهدها (provenance).</summary>
    private static async Task<IResult> GetNodeAsync(
        Guid nodeId,
        ApplicationDbContext dbContext,
        CancellationToken cancellationToken)
    {
        GraphNode? node = await dbContext.GraphNodes
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == nodeId, cancellationToken);
        if (node is null)
        {
            return Results.NotFound();
        }

        List<GraphSourceLink> links = await dbContext.GraphSourceLinks
            .AsNoTracking()
            .Where(link =>
                link.EntityKind == GraphEntityKind.Node && link.EntityId == nodeId)
            .OrderBy(link => link.Id)
            .ToListAsync(cancellationToken);

        IReadOnlyDictionary<Guid, string> documentNames =
            await DocumentNamesAsync(dbContext, links, cancellationToken);

        return Results.Ok(GraphDetailProjector.ProjectNode(node, links, documentNames));
    }

    /// <summary>جزئیاتِ یک یال: نوع/وزن/confidence، برچسبِ دو سر، و شاهدها.</summary>
    private static async Task<IResult> GetEdgeAsync(
        Guid edgeId,
        ApplicationDbContext dbContext,
        CancellationToken cancellationToken)
    {
        GraphEdge? edge = await dbContext.GraphEdges
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == edgeId, cancellationToken);
        if (edge is null)
        {
            return Results.NotFound();
        }

        Guid[] endpointIds = [edge.SourceNodeId, edge.TargetNodeId];
        Dictionary<Guid, string> labels = await dbContext.GraphNodes
            .AsNoTracking()
            .Where(node => endpointIds.Contains(node.Id))
            .ToDictionaryAsync(node => node.Id, node => node.Label, cancellationToken);

        List<GraphSourceLink> links = await dbContext.GraphSourceLinks
            .AsNoTracking()
            .Where(link =>
                link.EntityKind == GraphEntityKind.Edge && link.EntityId == edgeId)
            .OrderBy(link => link.Id)
            .ToListAsync(cancellationToken);

        IReadOnlyDictionary<Guid, string> documentNames =
            await DocumentNamesAsync(dbContext, links, cancellationToken);

        return Results.Ok(GraphDetailProjector.ProjectEdge(
            edge,
            labels.GetValueOrDefault(edge.SourceNodeId),
            labels.GetValueOrDefault(edge.TargetNodeId),
            links,
            documentNames));
    }

    /// <summary>جزئیاتِ یک جامعه: گزارشِ تولیدشده و فهرستِ اعضا.</summary>
    private static async Task<IResult> GetCommunityAsync(
        Guid communityId,
        ApplicationDbContext dbContext,
        CancellationToken cancellationToken)
    {
        GraphCommunity? community = await dbContext.GraphCommunities
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == communityId, cancellationToken);
        if (community is null)
        {
            return Results.NotFound();
        }

        Guid[] memberIds = [.. community.MemberNodeIds];
        List<GraphNode> members = memberIds.Length == 0
            ? []
            : await dbContext.GraphNodes
                .AsNoTracking()
                .Where(node => memberIds.Contains(node.Id))
                .ToListAsync(cancellationToken);

        return Results.Ok(GraphDetailProjector.ProjectCommunity(community, members));
    }

    /// <summary>
    /// جست‌وجوی گراف (Local/Semantic/Global/Hybrid). contextِ مرتبط + citation به گراف
    /// را برمی‌گرداند؛ تولیدِ پاسخِ زبانی بعداً در لایهٔ چت انجام می‌شود.
    /// </summary>
    private static async Task<IResult> SearchAsync(
        GraphSearchRequest request,
        IGraphSearchService search,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
        {
            return Results.BadRequest(new { error = "پرسش نمی‌تواند خالی باشد." });
        }

        GraphSearchMode mode = Enum.TryParse(request.Mode, ignoreCase: true, out GraphSearchMode parsed)
            ? parsed
            : GraphSearchMode.Hybrid;

        GraphSearchResult result = await search.SearchAsync(
            request.Question,
            mode,
            request.Limit ?? 10,
            cancellationToken);

        return Results.Ok(result);
    }

    private sealed record GraphSearchRequest(string Question, string? Mode, int? Limit);

    /// <summary>نامِ اسنادِ ارجاع‌شده در لینک‌ها را برای نمایش در شاهدها برمی‌گرداند.</summary>
    private static async Task<IReadOnlyDictionary<Guid, string>> DocumentNamesAsync(
        ApplicationDbContext dbContext,
        IReadOnlyList<GraphSourceLink> links,
        CancellationToken cancellationToken)
    {
        Guid[] documentIds = [.. links.Select(link => link.DocumentId).Distinct()];
        if (documentIds.Length == 0)
        {
            return new Dictionary<Guid, string>();
        }

        return await dbContext.KnowledgeDocuments
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(document => documentIds.Contains(document.Id))
            .ToDictionaryAsync(
                document => document.Id,
                document => document.FileName,
                cancellationToken);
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
