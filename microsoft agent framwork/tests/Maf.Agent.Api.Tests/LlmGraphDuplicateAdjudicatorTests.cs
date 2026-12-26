using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.GraphRag.Infrastructure;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;

namespace Maf.Agent.Api.Tests;

public sealed class LlmGraphDuplicateAdjudicatorTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    [Fact]
    public async Task Returns_true_when_the_model_confirms_the_same_entity()
    {
        QueueChatClient client = new("""{ "same_entity": true, "reason": "abbreviation" }""");
        LlmGraphDuplicateAdjudicator adjudicator = Create(client);

        bool same = await adjudicator.AreSameEntityAsync(
            Node("United States", "place"),
            Node("USA", "place"),
            CancellationToken.None);

        Assert.True(same);
        Assert.Single(client.Requests);
    }

    [Fact]
    public async Task Returns_false_when_the_model_rejects()
    {
        QueueChatClient client = new("""{ "same_entity": false, "reason": "different places" }""");
        LlmGraphDuplicateAdjudicator adjudicator = Create(client);

        bool same = await adjudicator.AreSameEntityAsync(
            Node("Austin", "place"),
            Node("Boston", "place"),
            CancellationToken.None);

        Assert.False(same);
    }

    [Fact]
    public async Task Returns_false_without_calling_the_model_when_disabled()
    {
        QueueChatClient client = new();
        LlmGraphDuplicateAdjudicator adjudicator = Create(client: null);

        bool same = await adjudicator.AreSameEntityAsync(
            Node("United States", "place"),
            Node("USA", "place"),
            CancellationToken.None);

        Assert.False(same);
        Assert.False(adjudicator.IsEnabled);
        Assert.Empty(client.Requests);
    }

    [Fact]
    public async Task Returns_false_without_calling_the_model_for_different_types()
    {
        QueueChatClient client = new("""{ "same_entity": true, "reason": "x" }""");
        LlmGraphDuplicateAdjudicator adjudicator = Create(client);

        bool same = await adjudicator.AreSameEntityAsync(
            Node("Mercury", "place"),
            Node("Mercury", "person"),
            CancellationToken.None);

        Assert.False(same);
        Assert.Empty(client.Requests);
    }

    private static LlmGraphDuplicateAdjudicator Create(IChatClient? client) =>
        new(client, NullLogger<LlmGraphDuplicateAdjudicator>.Instance);

    private static GraphNode Node(string label, string type) =>
        GraphNode.Create(Guid.NewGuid(), label, NodeType.From(type), ConfidenceLabel.Extracted, Now);

    private sealed class QueueChatClient(params string[] responses) : IChatClient
    {
        private readonly Queue<string> _responses = new(responses);

        public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            Requests.Add([.. messages]);
            string json = _responses.Count > 0 ? _responses.Dequeue() : "{}";
            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, json)));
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
