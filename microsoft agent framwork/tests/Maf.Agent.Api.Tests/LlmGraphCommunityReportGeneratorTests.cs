using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.GraphRag.Infrastructure.Communities;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Maf.Agent.Api.Tests;

public sealed class LlmGraphCommunityReportGeneratorTests
{
    [Fact]
    public async Task Derives_a_report_without_the_model_for_a_small_community()
    {
        QueueChatClient client = new();
        LlmGraphCommunityReportGenerator generator = Create(client, minCommunitySize: 2);

        CommunityReport report = await generator.GenerateAsync(
            Context([("United States", "place")]),
            CancellationToken.None);

        Assert.Equal("derived", report.Model);
        Assert.Equal(0, report.TokenUsage);
        Assert.Equal("United States", report.Title);
        Assert.Empty(client.Requests);
    }

    [Fact]
    public async Task Derives_a_report_when_no_chat_client_is_available()
    {
        LlmGraphCommunityReportGenerator generator = Create(client: null, minCommunitySize: 2);

        CommunityReport report = await generator.GenerateAsync(
            Context([("Ada", "person"), ("Analytical Engine", "machine")]),
            CancellationToken.None);

        Assert.Equal("derived", report.Model);
    }

    [Fact]
    public async Task Uses_the_model_for_a_large_community()
    {
        QueueChatClient client = new(
            """{ "title": "Early Computing", "summary": "Ada and the engine." }""")
        {
            ModelId = "test-model",
            TokenCount = 42,
        };
        LlmGraphCommunityReportGenerator generator = Create(client, minCommunitySize: 2);

        CommunityReport report = await generator.GenerateAsync(
            Context([("Ada", "person"), ("Analytical Engine", "machine")]),
            CancellationToken.None);

        Assert.Equal("Early Computing", report.Title);
        Assert.Equal("Ada and the engine.", report.Summary);
        Assert.Equal("test-model", report.Model);
        Assert.Equal(42, report.TokenUsage);
        Assert.Single(client.Requests);
    }

    [Fact]
    public async Task Falls_back_to_a_derived_report_on_an_invalid_payload()
    {
        QueueChatClient client = new("{ }");
        LlmGraphCommunityReportGenerator generator = Create(client, minCommunitySize: 2);

        CommunityReport report = await generator.GenerateAsync(
            Context([("Ada", "person"), ("Analytical Engine", "machine")]),
            CancellationToken.None);

        Assert.Equal("derived", report.Model);
        Assert.Single(client.Requests);
    }

    private static CommunityReportContext Context((string Label, string Type)[] members) =>
        new(
            [.. members.Select(member => new CommunityReportMember(member.Label, member.Type))],
            []);

    private static LlmGraphCommunityReportGenerator Create(IChatClient? client, int minCommunitySize) =>
        new(
            client,
            TimeProvider.System,
            Options.Create(new GraphCommunityOptions { MinCommunitySize = minCommunitySize }),
            NullLogger<LlmGraphCommunityReportGenerator>.Instance);

    private sealed class QueueChatClient(params string[] responses) : IChatClient
    {
        private readonly Queue<string> _responses = new(responses);

        public List<IReadOnlyList<ChatMessage>> Requests { get; } = [];

        public string? ModelId { get; set; }

        public long? TokenCount { get; set; }

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages,
            ChatOptions? options = null,
            CancellationToken cancellationToken = default)
        {
            Requests.Add([.. messages]);
            string json = _responses.Count > 0 ? _responses.Dequeue() : "{}";
            ChatResponse response = new(new ChatMessage(ChatRole.Assistant, json))
            {
                ModelId = ModelId,
                Usage = TokenCount is null ? null : new UsageDetails { TotalTokenCount = TokenCount },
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
