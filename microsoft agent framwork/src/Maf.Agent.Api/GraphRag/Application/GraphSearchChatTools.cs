using System.ComponentModel;
using Microsoft.Extensions.AI;

namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// چهار ابزار جست‌وجوی گراف برای چت اختصاصی گراف. هر ابزار همان
/// <see cref="IGraphSearchService"/> را با یک حالت صدا می‌زند و context به‌همراه
/// citation را به مدل برمی‌گرداند.
/// </summary>
public sealed class GraphSearchChatTools(
    IHttpContextAccessor http,
    IServiceScopeFactory scopes)
{
    private const int DefaultLimit = 10;

    public IReadOnlyList<AITool> Create() =>
    [
        AIFunctionFactory.Create(
            SearchLocalAsync,
            name: "graph_search_local",
            description: "Search the knowledge graph for a specific entity, label, or relationship and return matching document chunks with node, chunk, and document citations."),
        AIFunctionFactory.Create(
            SearchSemanticAsync,
            name: "graph_search_semantic",
            description: "Search document chunks by meaning using the knowledge embedding model and return the closest chunks with node, chunk, and document citations."),
        AIFunctionFactory.Create(
            SearchGlobalAsync,
            name: "graph_search_global",
            description: "Search community titles and summaries for an overview of the knowledge graph and return the matching communities."),
        AIFunctionFactory.Create(
            SearchHybridAsync,
            name: "graph_search_hybrid",
            description: "Combine community overview, local entity search, and semantic chunk search, and return context with citations."),
    ];

    [Description("Local graph search over node labels and descriptions.")]
    private Task<GraphSearchResult> SearchLocalAsync(
        [Description("The user's question, or any phrase of it.")] string question,
        CancellationToken cancellationToken) =>
        SearchAsync(question, GraphSearchMode.Local, cancellationToken);

    [Description("Semantic search over document chunk embeddings.")]
    private Task<GraphSearchResult> SearchSemanticAsync(
        [Description("The user's question, or any phrase of it.")] string question,
        CancellationToken cancellationToken) =>
        SearchAsync(question, GraphSearchMode.Semantic, cancellationToken);

    [Description("Global search over community reports.")]
    private Task<GraphSearchResult> SearchGlobalAsync(
        [Description("The user's question, or any phrase of it.")] string question,
        CancellationToken cancellationToken) =>
        SearchAsync(question, GraphSearchMode.Global, cancellationToken);

    [Description("Hybrid search combining global, local, and semantic search.")]
    private Task<GraphSearchResult> SearchHybridAsync(
        [Description("The user's question, or any phrase of it.")] string question,
        CancellationToken cancellationToken) =>
        SearchAsync(question, GraphSearchMode.Hybrid, cancellationToken);

    private async Task<GraphSearchResult> SearchAsync(
        string question,
        GraphSearchMode mode,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(question))
        {
            return new GraphSearchResult(
                question ?? string.Empty,
                mode,
                "پرسش خالی است.",
                new GraphSearchCitations([], [], [], []));
        }

        if (http.HttpContext is HttpContext httpContext)
        {
            IGraphSearchService search = httpContext.RequestServices.GetRequiredService<IGraphSearchService>();
            return await search.SearchAsync(question.Trim(), mode, DefaultLimit, cancellationToken);
        }

        await using AsyncServiceScope scope = scopes.CreateAsyncScope();
        IGraphSearchService scoped = scope.ServiceProvider.GetRequiredService<IGraphSearchService>();
        return await scoped.SearchAsync(question.Trim(), mode, DefaultLimit, cancellationToken);
    }
}
