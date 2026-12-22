using Maf.Agent.Api.GraphRag.Application;
using Microsoft.Extensions.Options;
using Neo4j.Driver;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// اسنپ‌شاتِ موجودیت‌های گراف را با Cypherِ idempotent روی Neo4j اعمال می‌کند.
/// گره‌ها هیبریدند: لیبلِ پایهٔ <c>:GraphNode</c> (کلیدِ یکتاییِ id) به‌علاوهٔ لیبلِ
/// دومِ پویا برابرِ نوعِ گره (از طریق <c>apoc.create.addLabels</c>). یال‌ها رابطهٔ
/// typedِ پویا برابرِ نوعِ رابطه‌اند (از طریق <c>apoc.merge.relationship</c>). گاردِ
/// نسخه در <c>SET</c> از عقب‌رفتنِ وضعیت بر اثرِ اعمالِ خارج‌ازترتیب جلوگیری می‌کند.
/// جامعه گرهِ مستقل در گراف ندارد؛ عضویت فقط به‌صورت propertyِ <c>communityId</c> روی
/// گره‌ها علامت می‌خورد و خودِ گزارشِ جامعه تنها در Postgres نگه‌داری می‌شود.
/// </summary>
public sealed class Neo4jGraphProjectionWriter(
    IDriver driver,
    IOptions<GraphRagNeo4jOptions> options)
    : IGraphProjectionWriter
{
    private readonly string _database = options.Value.Database;

    private const string UpsertNodeCypher =
        """
        MERGE (n:GraphNode {id: $id})
        SET n += CASE WHEN coalesce(n.version, -1) <= $version THEN $props ELSE {} END
        WITH n
        CALL apoc.create.addLabels(n, [$typeLabel]) YIELD node
        RETURN node
        """;

    private const string DeleteNodeCypher =
        """
        MATCH (n:GraphNode {id: $id})
        DETACH DELETE n
        """;

    private const string UpsertEdgeCypher =
        """
        MERGE (s:GraphNode {id: $sourceId})
        MERGE (t:GraphNode {id: $targetId})
        WITH s, t
        CALL apoc.merge.relationship(s, $relType, {id: $id}, {}, t, {}) YIELD rel
        SET rel += CASE WHEN coalesce(rel.version, -1) <= $version THEN $props ELSE {} END
        RETURN rel
        """;

    private const string DeleteEdgeCypher =
        """
        MATCH ()-[r]->()
        WHERE r.id = $id
        DELETE r
        """;

    // جامعه گرهِ جدا ندارد: ابتدا communityId را از گره‌هایی که دیگر عضو نیستند پاک
    // می‌کند، سپس روی اعضای فعلی علامت می‌زند. aggregation یک ردیف تضمین می‌کند تا حتی
    // بی‌هیچ گرهِ کهنه، UNWIND اعضا اجرا شود.
    private const string UpsertCommunityCypher =
        """
        MATCH (stale:GraphNode)
        WHERE stale.communityId = $id AND NOT stale.id IN $memberIds
        REMOVE stale.communityId
        WITH count(*) AS cleared
        UNWIND $memberIds AS memberId
        MERGE (n:GraphNode {id: memberId})
        SET n.communityId = $id
        """;

    private const string DeleteCommunityCypher =
        """
        MATCH (n:GraphNode)
        WHERE n.communityId = $id
        REMOVE n.communityId
        """;

    public Task UpsertNodeAsync(GraphNodeSnapshot node, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(node);
        Dictionary<string, object?> props = new()
        {
            ["label"] = node.Label,
            ["type"] = node.Type,
            ["confidence"] = node.Confidence,
            ["mergedIntoId"] = node.MergedIntoId?.ToString(),
            ["aliases"] = node.Aliases.ToArray(),
            ["version"] = node.Version,
            ["createdAt"] = node.CreatedAt,
            ["updatedAt"] = node.UpdatedAt,
        };
        return RunAsync(
            UpsertNodeCypher,
            new Dictionary<string, object?>
            {
                ["id"] = node.Id.ToString(),
                ["version"] = node.Version,
                ["props"] = props,
                ["typeLabel"] = node.Type,
            },
            cancellationToken);
    }

    public Task DeleteNodeAsync(Guid nodeId, CancellationToken cancellationToken) =>
        RunAsync(
            DeleteNodeCypher,
            new Dictionary<string, object?> { ["id"] = nodeId.ToString() },
            cancellationToken);

    public Task UpsertEdgeAsync(GraphEdgeSnapshot edge, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(edge);
        Dictionary<string, object?> props = new()
        {
            ["type"] = edge.Type,
            ["weight"] = edge.Weight,
            ["confidence"] = edge.Confidence,
            ["sourceId"] = edge.SourceNodeId.ToString(),
            ["targetId"] = edge.TargetNodeId.ToString(),
            ["version"] = edge.Version,
            ["createdAt"] = edge.CreatedAt,
            ["updatedAt"] = edge.UpdatedAt,
        };
        return RunAsync(
            UpsertEdgeCypher,
            new Dictionary<string, object?>
            {
                ["id"] = edge.Id.ToString(),
                ["sourceId"] = edge.SourceNodeId.ToString(),
                ["targetId"] = edge.TargetNodeId.ToString(),
                ["relType"] = edge.Type,
                ["version"] = edge.Version,
                ["props"] = props,
            },
            cancellationToken);
    }

    public Task DeleteEdgeAsync(Guid edgeId, CancellationToken cancellationToken) =>
        RunAsync(
            DeleteEdgeCypher,
            new Dictionary<string, object?> { ["id"] = edgeId.ToString() },
            cancellationToken);

    public Task UpsertCommunityAsync(
        GraphCommunitySnapshot community,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(community);
        string[] memberIds = [.. community.MemberNodeIds.Select(id => id.ToString())];
        return RunAsync(
            UpsertCommunityCypher,
            new Dictionary<string, object?>
            {
                ["id"] = community.Id.ToString(),
                ["memberIds"] = memberIds,
            },
            cancellationToken);
    }

    public Task DeleteCommunityAsync(Guid communityId, CancellationToken cancellationToken) =>
        RunAsync(
            DeleteCommunityCypher,
            new Dictionary<string, object?> { ["id"] = communityId.ToString() },
            cancellationToken);

    private async Task RunAsync(
        string cypher,
        IDictionary<string, object?> parameters,
        CancellationToken cancellationToken)
    {
        await using IAsyncSession session = driver.AsyncSession(
            configure => configure.WithDatabase(_database));
        await session.ExecuteWriteAsync(
            async tx =>
            {
                IResultCursor cursor = await tx.RunAsync(cypher, parameters);
                await cursor.ConsumeAsync();
            });
    }
}
