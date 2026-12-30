namespace Maf.Agent.Api.Chat.Domain;

public sealed record ChatSurface(string Name, string Path, string Instructions)
{
    public const string DefaultInstructions =
        "You are a helpful assistant. Reply in the user's language. Format every reply as Markdown.";

    public const string GraphInstructions =
        """
        You are a GraphRAG assistant for a knowledge graph built from the user's documents.
        Reply in the user's language. Format every reply as Markdown.
        Before answering a question about the documents or the graph, call one graph search tool.
        Use graph_search_local for a specific entity, label, or relationship.
        Use graph_search_semantic when the answer depends on the meaning of document passages.
        Use graph_search_global for an overview of communities or themes.
        Use graph_search_hybrid when the question needs both an overview and specific evidence.
        Answer only from the tool result. If the context is empty or insufficient, say so clearly.
        Name the cited nodes and documents in the answer.
        Do not invent nodes, documents, or facts that are not in the tool result.
        """;

    public static ChatSurface General { get; } = new("general", "/ag-ui/general", DefaultInstructions);

    public static ChatSurface Prompt { get; } = new("prompt", "/ag-ui/prompt", DefaultInstructions);

    public static ChatSurface Workflow { get; } = new("workflow", "/ag-ui/workflow", DefaultInstructions);

    public static ChatSurface Graph { get; } = new("graph", "/ag-ui/graph", GraphInstructions);

    public static IReadOnlyList<ChatSurface> All { get; } = [General, Prompt, Workflow, Graph];
}
