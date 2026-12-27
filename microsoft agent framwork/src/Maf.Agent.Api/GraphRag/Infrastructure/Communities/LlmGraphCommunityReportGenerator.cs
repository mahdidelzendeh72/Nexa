using System.Text;
using System.Text.Json.Serialization;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace Maf.Agent.Api.GraphRag.Infrastructure.Communities;

/// <summary>
/// گزارشِ جامعه (عنوان + خلاصه) می‌سازد. جامعه‌های با اعضای کم‌تر از
/// <see cref="GraphCommunityOptions.MinCommunitySize"/> یا وقتی LLM در دسترس نیست،
/// گزارشِ «مشتق» می‌گیرند که مستقیم از برچسبِ گره‌ها ساخته می‌شود (بدونِ هزینهٔ LLM).
/// بقیه با LLM و خروجیِ structured خلاصه می‌شوند؛ هر خطا یا پاسخِ نامعتبر به گزارشِ مشتق
/// بازمی‌گردد تا همیشه یک گزارشِ معتبر تولید شود.
/// </summary>
public sealed class LlmGraphCommunityReportGenerator(
    IChatClient? chatClient,
    TimeProvider timeProvider,
    IOptions<GraphCommunityOptions> options,
    ILogger<LlmGraphCommunityReportGenerator> logger)
    : IGraphCommunityReportGenerator
{
    private const string DerivedModel = "derived";
    private static readonly ChatOptions RequestOptions = new() { Temperature = 0f };
    private readonly GraphCommunityOptions _options = options.Value;

    public async Task<CommunityReport> GenerateAsync(
        CommunityReportContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        DateTimeOffset now = timeProvider.GetUtcNow();

        if (chatClient is null || context.Members.Count < _options.MinCommunitySize)
        {
            return Derived(context, now);
        }

        List<ChatMessage> messages =
        [
            new(ChatRole.System, SystemPrompt),
            new(ChatRole.User, BuildPrompt(context)),
        ];

        try
        {
            ChatResponse<ReportPayload> response =
                await chatClient.GetResponseAsync<ReportPayload>(
                    messages,
                    RequestOptions,
                    useJsonSchemaResponseFormat: true,
                    cancellationToken);

            if (!response.TryGetResult(out ReportPayload? payload) ||
                payload is null ||
                string.IsNullOrWhiteSpace(payload.Title) ||
                string.IsNullOrWhiteSpace(payload.Summary))
            {
                return Derived(context, now);
            }

            string model = string.IsNullOrWhiteSpace(response.ModelId)
                ? "unknown"
                : response.ModelId!;
            int tokenUsage = (int)Math.Min(
                int.MaxValue,
                response.Usage?.TotalTokenCount ?? 0);

            return CommunityReport.Create(Truncate(payload.Title), payload.Summary, model, tokenUsage, now);
        }
        catch (Exception exception) when (
            exception is not OperationCanceledException ||
            !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                exception,
                "Community report generation failed; falling back to a derived report.");
            return Derived(context, now);
        }
    }

    // گزارشِ مشتق از برچسبِ اعضا، بدونِ LLM.
    private static CommunityReport Derived(CommunityReportContext context, DateTimeOffset now)
    {
        string[] labels = [.. context.Members.Select(member => member.Label)];
        string title = labels.Length == 0 ? "(empty community)" : Truncate(string.Join(", ", labels));

        string summary = context.Members.Count switch
        {
            0 => "An empty community with no members.",
            1 => $"A single-entity community: {context.Members[0].Label} "
                + $"({context.Members[0].Type}).",
            _ => $"A community of {context.Members.Count} related entities: "
                + $"{string.Join(", ", labels)}.",
        };

        return CommunityReport.Create(title, summary, DerivedModel, 0, now);
    }

    private static string BuildPrompt(CommunityReportContext context)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Entities:");
        foreach (CommunityReportMember member in context.Members)
        {
            builder.AppendLine($"- {member.Label} ({member.Type})");
        }

        if (context.Relationships.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("Relationships:");
            foreach (CommunityReportRelationship relationship in context.Relationships)
            {
                builder.AppendLine(
                    $"- {relationship.Source} --{relationship.Type}--> {relationship.Target}");
            }
        }

        builder.AppendLine();
        builder.AppendLine(
            "Write a short title and a concise summary describing this community as a whole.");
        return builder.ToString();
    }

    private static string Truncate(string value) =>
        value.Length <= CommunityReport.MaxTitleLength
            ? value
            : value[..CommunityReport.MaxTitleLength];

    private const string SystemPrompt =
        """
        You are a knowledge-graph analyst. You are given the entities of one community and
        the relationships among them. Produce:
        - title: a short, specific name for the community (a few words).
        - summary: a concise, factual paragraph describing what the community is about and
          how its entities relate.

        Base everything only on the provided entities and relationships. Do not invent facts.
        """;

    private sealed class ReportPayload
    {
        [JsonPropertyName("title")]
        public string? Title { get; set; }

        [JsonPropertyName("summary")]
        public string? Summary { get; set; }
    }
}
