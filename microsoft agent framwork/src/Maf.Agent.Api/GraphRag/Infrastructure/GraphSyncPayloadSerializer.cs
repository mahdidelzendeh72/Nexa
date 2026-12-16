using System.Text.Json;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// یک موجودیتِ گراف را به اسنپ‌شات تبدیل و برای payloadِ Outbox سریالایز می‌کند.
/// همان گزینهٔ «اسنپ‌شات کامل»: payload خودکفاست و Sync Worker بدون خواندنِ مجددِ
/// Postgres می‌تواند آن را روی Neo4j اعمال کند.
/// </summary>
public static class GraphSyncPayloadSerializer
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static string Serialize(GraphNode node) =>
        JsonSerializer.Serialize(ToSnapshot(node), Options);

    public static string Serialize(GraphEdge edge) =>
        JsonSerializer.Serialize(ToSnapshot(edge), Options);

    public static string Serialize(GraphCommunity community) =>
        JsonSerializer.Serialize(ToSnapshot(community), Options);

    public static GraphNodeSnapshot DeserializeNode(string payload) =>
        JsonSerializer.Deserialize<GraphNodeSnapshot>(payload, Options)
        ?? throw new InvalidOperationException("A node payload could not be deserialized.");

    public static GraphEdgeSnapshot DeserializeEdge(string payload) =>
        JsonSerializer.Deserialize<GraphEdgeSnapshot>(payload, Options)
        ?? throw new InvalidOperationException("An edge payload could not be deserialized.");

    public static GraphCommunitySnapshot DeserializeCommunity(string payload) =>
        JsonSerializer.Deserialize<GraphCommunitySnapshot>(payload, Options)
        ?? throw new InvalidOperationException("A community payload could not be deserialized.");

    public static GraphNodeSnapshot ToSnapshot(GraphNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return new GraphNodeSnapshot(
            node.Id,
            node.Label,
            node.Type.Value,
            node.Confidence.ToString(),
            node.MergedIntoId,
            [.. node.Aliases],
            node.Version,
            node.CreatedAt,
            node.UpdatedAt);
    }

    public static GraphEdgeSnapshot ToSnapshot(GraphEdge edge)
    {
        ArgumentNullException.ThrowIfNull(edge);
        return new GraphEdgeSnapshot(
            edge.Id,
            edge.SourceNodeId,
            edge.TargetNodeId,
            edge.Type.Value,
            edge.Weight,
            edge.Confidence.ToString(),
            edge.Version,
            edge.CreatedAt,
            edge.UpdatedAt);
    }

    public static GraphCommunitySnapshot ToSnapshot(GraphCommunity community)
    {
        ArgumentNullException.ThrowIfNull(community);
        CommunityReportSnapshot? report = community.Report is { } value
            ? new CommunityReportSnapshot(
                value.Title,
                value.Summary,
                value.Model,
                value.TokenUsage,
                value.GeneratedAt)
            : null;
        return new GraphCommunitySnapshot(
            community.Id,
            report,
            [.. community.MemberNodeIds],
            community.Version,
            community.CreatedAt,
            community.UpdatedAt);
    }
}
