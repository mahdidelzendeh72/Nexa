using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Infrastructure;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Maf.Agent.Api.Tests;

public sealed class StructuredGraphEntityExtractorTests
{
    [Fact]
    public async Task Disabled_extractor_returns_empty_without_calling_the_model()
    {
        QueueChatClient client = new();
        StructuredGraphEntityExtractor extractor = Create(client: null, maxGleanings: 0);

        GraphExtractionResult result = await extractor.ExtractAsync("text", CancellationToken.None);

        Assert.False(extractor.IsEnabled);
        Assert.Same(GraphExtractionResult.Empty, result);
        Assert.Empty(client.Requests);
    }

    [Fact]
    public async Task Extracts_entities_and_relationships_and_sums_tokens()
    {
        QueueChatClient client = new(
            (
                """
                {
                  "entities": [
                    { "name": "Alice", "type": "person", "description": "an author" },
                    { "name": "Graph", "type": "concept", "description": "a structure" }
                  ],
                  "relationships": [
                    { "source": "Alice", "target": "Graph", "type": "defines",
                      "description": "Alice defines the graph", "strength": 8 }
                  ]
                }
                """,
                42));
        StructuredGraphEntityExtractor extractor = Create(client, maxGleanings: 0);

        GraphExtractionResult result = await extractor.ExtractAsync("some text", CancellationToken.None);

        Assert.True(extractor.IsEnabled);
        Assert.Equal(42, result.Tokens);
        Assert.Equal(2, result.Entities.Count);
        Assert.Contains(result.Entities, entity => entity is { Name: "Alice", Type: "person" });
        ExtractedRelationship relationship = Assert.Single(result.Relationships);
        Assert.Equal("Alice", relationship.Source);
        Assert.Equal("Graph", relationship.Target);
        Assert.Equal("defines", relationship.Type);
        Assert.Equal(8, relationship.Strength);
        Assert.Single(client.Requests);
    }

    [Fact]
    public async Task Gleaning_adds_new_entities_and_deduplicates_overlaps()
    {
        QueueChatClient client = new(
            (
                """
                { "entities": [ { "name": "Alice", "type": "person", "description": "a" },
                                { "name": "Bob", "type": "person", "description": "b" } ],
                  "relationships": [] }
                """,
                10),
            (
                """
                { "entities": [ { "name": "Bob", "type": "person", "description": "dup" },
                                { "name": "Carol", "type": "person", "description": "c" } ],
                  "relationships": [] }
                """,
                5));
        StructuredGraphEntityExtractor extractor = Create(client, maxGleanings: 1);

        GraphExtractionResult result = await extractor.ExtractAsync("text", CancellationToken.None);

        Assert.Equal(15, result.Tokens);
        Assert.Equal(3, result.Entities.Count);
        Assert.Equal(
            ["Alice", "Bob", "Carol"],
            result.Entities.Select(entity => entity.Name).OrderBy(name => name).ToArray());
        Assert.Equal(2, client.Requests.Count);
        Assert.Contains(
            client.Requests[1],
            message => message.Text.Contains("additional", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Skips_invalid_entries_and_sanitizes_negative_strength()
    {
        QueueChatClient client = new(
            (
                """
                { "entities": [ { "name": "", "type": "person", "description": "blank" },
                                { "name": "Alice", "type": "person", "description": "ok" } ],
                  "relationships": [
                    { "source": "Alice", "target": "", "type": "knows", "description": "x", "strength": 3 },
                    { "source": "Alice", "target": "Graph", "type": "defines", "description": "y", "strength": -4 }
                  ] }
                """,
                0));
        StructuredGraphEntityExtractor extractor = Create(client, maxGleanings: 0);

        GraphExtractionResult result = await extractor.ExtractAsync("text", CancellationToken.None);

        Assert.Single(result.Entities);
        Assert.Equal("Alice", result.Entities[0].Name);
        ExtractedRelationship relationship = Assert.Single(result.Relationships);
        Assert.Equal("Graph", relationship.Target);
        Assert.Equal(0, relationship.Strength);
    }

    private static StructuredGraphEntityExtractor Create(IChatClient? client, int maxGleanings) =>
        new(
            client,
            Options.Create(new GraphRagExtractionOptions
            {
                Provider = client is null ? "None" : "Ollama",
                MaxGleanings = maxGleanings,
            }),
            NullLogger<StructuredGraphEntityExtractor>.Instance);

    /// <summary>یک <see cref="IChatClient"/>ِ ساختگی که پاسخ‌های JSON صف‌شده را بازمی‌گرداند.</summary>
    private sealed class QueueChatClient(params (string Json, long Tokens)[] responses) : IChatClient
    {
        private readonly Queue<(string Json, long Tokens)> _responses = new(responses);

        public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            Requests.Add([.. messages]);
            (string json, long tokens) = _responses.Count > 0 ? _responses.Dequeue() : ("{}", 0);
            ChatResponse response = new(new ChatMessage(ChatRole.Assistant, json))
            {
                Usage = new UsageDetails { TotalTokenCount = tokens },
            };
            return Task.FromResult(response);
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
