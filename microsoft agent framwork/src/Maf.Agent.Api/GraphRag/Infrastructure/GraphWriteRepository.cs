using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// پیاده‌سازیِ مسیرِ نوشتنِ گراف روی <see cref="ApplicationDbContext"/>. هر متدِ
/// تغییردهنده در کنارِ ردیابیِ تغییرِ aggregate، یک رکوردِ Outbox با اسنپ‌شاتِ کاملِ
/// موجودیت و نسخهٔ فعلیِ آن صف می‌کند (enqueueِ صریح). این رکوردها تنها هنگام
/// <see cref="GraphUnitOfWork.SaveChangesAsync"/> به‌صورت اتمی ذخیره می‌شوند.
/// </summary>
public sealed class GraphWriteRepository(
    ApplicationDbContext dbContext,
    TimeProvider timeProvider)
    : IGraphWriteRepository
{
    public Task<GraphNode?> FindNodeAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.GraphNodes.FirstOrDefaultAsync(node => node.Id == id, cancellationToken);

    public Task<GraphEdge?> FindEdgeAsync(Guid id, CancellationToken cancellationToken) =>
        dbContext.GraphEdges.FirstOrDefaultAsync(edge => edge.Id == id, cancellationToken);

    public Task<GraphCommunity?> FindCommunityAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        dbContext.GraphCommunities.FirstOrDefaultAsync(
            community => community.Id == id,
            cancellationToken);

    public async Task<IReadOnlyList<GraphCommunity>> GetCommunitiesAsync(
        CancellationToken cancellationToken) =>
        await dbContext.GraphCommunities.ToListAsync(cancellationToken);

    public async Task<GraphNode?> FindNodeByNaturalKeyAsync(
        string label,
        NodeType type,
        CancellationToken cancellationToken)
    {
        string normalizedLabel = label.Trim().ToLower();
        GraphNode? node = await dbContext.GraphNodes.FirstOrDefaultAsync(
            candidate => candidate.Type == type && candidate.Label.ToLower() == normalizedLabel,
            cancellationToken);

        // اگر گرهِ یافته‌شده یک tombstoneِ merged است، یک پرش به canonicalش می‌زنیم و همان
        // را برمی‌گردانیم. چون ادغام همیشه تک‌سطحی نگه داشته می‌شود (در GraphNodeMerger)،
        // canonical هیچ‌وقت خودش merged نیست و بیش از یک پرش لازم نمی‌شود. این‌طور
        // استخراجِ مجدد به‌جای چسبیدن به tombstone مستقیم به گرهِ اصلی وصل می‌شود.
        if (node is { MergedIntoId: Guid canonicalId })
        {
            node = await dbContext.GraphNodes.FirstOrDefaultAsync(
                candidate => candidate.Id == canonicalId,
                cancellationToken);
        }

        return node;
    }

    public Task<GraphEdge?> FindEdgeByEndpointsAsync(
        Guid sourceNodeId,
        Guid targetNodeId,
        RelationType type,
        CancellationToken cancellationToken) =>
        dbContext.GraphEdges.FirstOrDefaultAsync(
            edge => edge.SourceNodeId == sourceNodeId &&
                edge.TargetNodeId == targetNodeId &&
                edge.Type == type,
            cancellationToken);

    public void AddNode(GraphNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        dbContext.GraphNodes.Add(node);
        Enqueue(
            GraphEntityKind.Node,
            node.Id,
            GraphSyncOperation.Insert,
            node.Version,
            GraphSyncPayloadSerializer.Serialize(node));
    }

    public void UpdateNode(GraphNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        Enqueue(
            GraphEntityKind.Node,
            node.Id,
            GraphSyncOperation.Update,
            node.Version,
            GraphSyncPayloadSerializer.Serialize(node));
    }

    public void RemoveNode(GraphNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        dbContext.GraphNodes.Remove(node);
        Enqueue(
            GraphEntityKind.Node,
            node.Id,
            GraphSyncOperation.Delete,
            node.Version,
            GraphSyncPayloadSerializer.Serialize(node));
    }

    public void ProjectNodeDeletion(GraphNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        // رکوردِ Postgres دست‌نخورده می‌ماند (tombstone)؛ فقط Neo4j را حذف می‌کنیم.
        Enqueue(
            GraphEntityKind.Node,
            node.Id,
            GraphSyncOperation.Delete,
            node.Version,
            GraphSyncPayloadSerializer.Serialize(node));
    }

    public void AddEdge(GraphEdge edge)
    {
        ArgumentNullException.ThrowIfNull(edge);
        dbContext.GraphEdges.Add(edge);
        Enqueue(
            GraphEntityKind.Edge,
            edge.Id,
            GraphSyncOperation.Insert,
            edge.Version,
            GraphSyncPayloadSerializer.Serialize(edge));
    }

    public void UpdateEdge(GraphEdge edge)
    {
        ArgumentNullException.ThrowIfNull(edge);
        Enqueue(
            GraphEntityKind.Edge,
            edge.Id,
            GraphSyncOperation.Update,
            edge.Version,
            GraphSyncPayloadSerializer.Serialize(edge));
    }

    public void RemoveEdge(GraphEdge edge)
    {
        ArgumentNullException.ThrowIfNull(edge);
        dbContext.GraphEdges.Remove(edge);
        Enqueue(
            GraphEntityKind.Edge,
            edge.Id,
            GraphSyncOperation.Delete,
            edge.Version,
            GraphSyncPayloadSerializer.Serialize(edge));
    }

    public void AddCommunity(GraphCommunity community)
    {
        ArgumentNullException.ThrowIfNull(community);
        dbContext.GraphCommunities.Add(community);
        Enqueue(
            GraphEntityKind.Community,
            community.Id,
            GraphSyncOperation.Insert,
            community.Version,
            GraphSyncPayloadSerializer.Serialize(community));
    }

    public void UpdateCommunity(GraphCommunity community)
    {
        ArgumentNullException.ThrowIfNull(community);
        Enqueue(
            GraphEntityKind.Community,
            community.Id,
            GraphSyncOperation.Update,
            community.Version,
            GraphSyncPayloadSerializer.Serialize(community));
    }

    public void RemoveCommunity(GraphCommunity community)
    {
        ArgumentNullException.ThrowIfNull(community);
        dbContext.GraphCommunities.Remove(community);
        Enqueue(
            GraphEntityKind.Community,
            community.Id,
            GraphSyncOperation.Delete,
            community.Version,
            GraphSyncPayloadSerializer.Serialize(community));
    }

    public void AddSourceLink(GraphSourceLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        dbContext.GraphSourceLinks.Add(link);
    }

    public async Task<IReadOnlyList<GraphSourceLink>> GetSourceLinksByDocumentAsync(
        Guid documentId,
        CancellationToken cancellationToken) =>
        await dbContext.GraphSourceLinks
            .Where(link => link.DocumentId == documentId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<GraphSourceLink>> GetSourceLinksByEntityAsync(
        GraphEntityKind entityKind,
        Guid entityId,
        CancellationToken cancellationToken) =>
        await dbContext.GraphSourceLinks
            .Where(link => link.EntityKind == entityKind && link.EntityId == entityId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<GraphEdge>> GetIncidentEdgesAsync(
        Guid nodeId,
        CancellationToken cancellationToken) =>
        await dbContext.GraphEdges
            .Where(edge => edge.SourceNodeId == nodeId || edge.TargetNodeId == nodeId)
            .ToListAsync(cancellationToken);

    public Task<int> CountNodesMergedIntoAsync(
        Guid canonicalId,
        CancellationToken cancellationToken) =>
        dbContext.GraphNodes.CountAsync(
            node => node.MergedIntoId == canonicalId,
            cancellationToken);

    public async Task<IReadOnlyList<GraphNode>> GetNodesMergedIntoAsync(
        Guid canonicalId,
        CancellationToken cancellationToken) =>
        await dbContext.GraphNodes
            .Where(node => node.MergedIntoId == canonicalId)
            .ToListAsync(cancellationToken);

    public Task<int> CountOtherDocumentSourceLinksAsync(
        GraphEntityKind entityKind,
        Guid entityId,
        Guid documentId,
        CancellationToken cancellationToken) =>
        dbContext.GraphSourceLinks.CountAsync(
            link => link.EntityKind == entityKind &&
                link.EntityId == entityId &&
                link.DocumentId != documentId,
            cancellationToken);

    public void RemoveSourceLink(GraphSourceLink link)
    {
        ArgumentNullException.ThrowIfNull(link);
        dbContext.GraphSourceLinks.Remove(link);
    }

    private void Enqueue(
        GraphEntityKind entityKind,
        Guid entityId,
        GraphSyncOperation operation,
        int version,
        string payload) =>
        dbContext.GraphSyncOutbox.Add(GraphSyncOutboxEntry.Enqueue(
            entityKind,
            entityId,
            operation,
            payload,
            version,
            timeProvider.GetUtcNow()));
}
