using System.Net.Http.Json;

namespace Maf.Client.Graph;

public sealed class GraphApiClient(IHttpClientFactory httpClientFactory)
{
    private HttpClient Client => httpClientFactory.CreateClient("Backend");

    /// <summary>نمای گرافِ فعال (گره‌ها/یال‌ها/جامعه‌ها).</summary>
    public async Task<GraphSnapshot> GetSnapshotAsync(
        CancellationToken cancellationToken = default) =>
        await Client.GetFromJsonAsync<GraphSnapshot>("api/graph", cancellationToken)
            ?? new GraphSnapshot([], [], []);

    public Task<GraphNodeDetailView?> GetNodeAsync(
        Guid nodeId,
        CancellationToken cancellationToken = default) =>
        Client.GetFromJsonAsync<GraphNodeDetailView>(
            $"api/graph/nodes/{nodeId}",
            cancellationToken);

    public Task<GraphEdgeDetailView?> GetEdgeAsync(
        Guid edgeId,
        CancellationToken cancellationToken = default) =>
        Client.GetFromJsonAsync<GraphEdgeDetailView>(
            $"api/graph/edges/{edgeId}",
            cancellationToken);

    public Task<GraphCommunityDetailView?> GetCommunityAsync(
        Guid communityId,
        CancellationToken cancellationToken = default) =>
        Client.GetFromJsonAsync<GraphCommunityDetailView>(
            $"api/graph/communities/{communityId}",
            cancellationToken);

    /// <summary>تایم‌لاینِ مراحلِ ingestionِ یک سند (برای polling).</summary>
    public Task<DocumentStageTimelineView?> GetStagesAsync(
        Guid documentId,
        CancellationToken cancellationToken = default) =>
        Client.GetFromJsonAsync<DocumentStageTimelineView>(
            $"api/knowledge/documents/{documentId}/stages",
            cancellationToken);
}
