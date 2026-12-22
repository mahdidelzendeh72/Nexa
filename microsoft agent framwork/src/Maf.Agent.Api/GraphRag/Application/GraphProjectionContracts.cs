namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// سمتِ نوشتنِ گرافِ خواندنی (Neo4j). Sync Worker اسنپ‌شاتِ هر رکوردِ Outbox را با این
/// قرارداد روی Neo4j اعمال می‌کند. پیاده‌سازی باید idempotent باشد (MERGE) و گاردِ
/// نسخه را رعایت کند تا اعمالِ خارج‌ازترتیب/تکراری وضعیت را عقب نبرد.
/// </summary>
public interface IGraphProjectionWriter
{
    Task UpsertNodeAsync(GraphNodeSnapshot node, CancellationToken cancellationToken);

    Task DeleteNodeAsync(Guid nodeId, CancellationToken cancellationToken);

    Task UpsertEdgeAsync(GraphEdgeSnapshot edge, CancellationToken cancellationToken);

    Task DeleteEdgeAsync(Guid edgeId, CancellationToken cancellationToken);

    Task UpsertCommunityAsync(
        GraphCommunitySnapshot community,
        CancellationToken cancellationToken);

    Task DeleteCommunityAsync(Guid communityId, CancellationToken cancellationToken);
}
