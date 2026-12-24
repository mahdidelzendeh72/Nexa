using System.Text.Json.Serialization;
using Maf.Agent.Api.Chat.Application;
using Maf.Agent.Api.Chat.Infrastructure.Clients;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.Models.Domain;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// <see cref="IChatClient"/>ِ اختصاصیِ استخراجِ گراف را از <see cref="GraphRagExtractionOptions"/>
/// می‌سازد و به‌صورتِ singleton نگه می‌دارد (برخلافِ <c>SelectedChatClient</c> که وابسته
/// به HTTP-context است). وقتی provider غیرفعال باشد <see cref="Client"/> برابرِ null است.
/// </summary>
public sealed class GraphRagChatClientProvider : IDisposable
{
    public GraphRagChatClientProvider(IOptions<GraphRagExtractionOptions> options)
    {
        GraphRagExtractionOptions value = options.Value;
        ModelProviderKind? kind = value.Provider.Trim().ToLowerInvariant() switch
        {
            "ollama" => ModelProviderKind.Ollama,
            "openai" => ModelProviderKind.OpenAI,
            "openaicompatible" => ModelProviderKind.OpenAICompatible,
            _ => null, // None یا هر مقدارِ ناشناخته → استخراج غیرفعال.
        };
        if (kind is null)
        {
            return;
        }

        Client = ProviderChatClient.Create(new ChatConnection(
            kind.Value,
            ModelProtocol.ChatCompletions,
            value.Model,
            new Uri(value.Endpoint),
            string.IsNullOrWhiteSpace(value.ApiKey) ? null : value.ApiKey));
    }

    public IChatClient? Client { get; }

    public void Dispose() => (Client as IDisposable)?.Dispose();
}

/// <summary>
/// موجودیت و رابطه را با LLM و خروجیِ structured JSON (JSON Schema) از متنِ یک chunk
/// استخراج می‌کند. واژگانِ پایه را به‌عنوان پیشنهاد به مدل می‌دهد و اجازه می‌دهد نوعِ
/// تازه بسازد. با <see cref="GraphRagExtractionOptions.MaxGleanings"/> دورِ gleaning
/// برای یافتنِ موارد جامانده می‌زند و توکن را جمع می‌کند.
/// </summary>
public sealed class StructuredGraphEntityExtractor(
    IChatClient? chatClient,
    IOptions<GraphRagExtractionOptions> options,
    ILogger<StructuredGraphEntityExtractor> logger)
    : IGraphEntityExtractor
{
    private static readonly ChatOptions RequestOptions = new() { Temperature = 0f };

    private readonly GraphRagExtractionOptions _options = options.Value;

    public bool IsEnabled => chatClient is not null;

    public async Task<GraphExtractionResult> ExtractAsync(
        string chunkText,
        CancellationToken cancellationToken)
    {
        if (chatClient is null || string.IsNullOrWhiteSpace(chunkText))
        {
            return GraphExtractionResult.Empty;
        }

        List<ChatMessage> messages =
        [
            new(ChatRole.System, BuildSystemPrompt()),
            new(ChatRole.User, chunkText),
        ];

        Dictionary<(string, string), ExtractedEntity> entities = new();
        Dictionary<(string, string, string), ExtractedRelationship> relationships = new();
        long tokens = 0;

        ChatResponse<ExtractionPayload> response =
            await chatClient.GetResponseAsync<ExtractionPayload>(
                messages,
                RequestOptions,
                useJsonSchemaResponseFormat: true,
                cancellationToken);
        tokens += response.Usage?.TotalTokenCount ?? 0;
        int added = Merge(response, entities, relationships);

        for (int round = 0; round < _options.MaxGleanings; round++)
        {
            if (added == 0 && round > 0)
            {
                break;
            }

            messages.AddRange(response.Messages);
            messages.Add(new ChatMessage(ChatRole.User, GleaningPrompt));

            response = await chatClient.GetResponseAsync<ExtractionPayload>(
                messages,
                RequestOptions,
                useJsonSchemaResponseFormat: true,
                cancellationToken);
            tokens += response.Usage?.TotalTokenCount ?? 0;
            added = Merge(response, entities, relationships);
        }

        logger.LogDebug(
            "Graph extraction produced {Entities} entities and {Relationships} relationships ({Tokens} tokens).",
            entities.Count,
            relationships.Count,
            tokens);

        return new GraphExtractionResult(
            [.. entities.Values],
            [.. relationships.Values],
            tokens);
    }

    private static int Merge(
        ChatResponse<ExtractionPayload> response,
        Dictionary<(string, string), ExtractedEntity> entities,
        Dictionary<(string, string, string), ExtractedRelationship> relationships)
    {
        if (!response.TryGetResult(out ExtractionPayload? payload) || payload is null)
        {
            return 0;
        }

        int added = 0;

        foreach (EntityDto dto in payload.Entities ?? [])
        {
            string name = (dto.Name ?? string.Empty).Trim();
            string type = (dto.Type ?? string.Empty).Trim();
            if (name.Length == 0 || type.Length == 0)
            {
                continue;
            }

            (string, string) key = (name.ToLowerInvariant(), type.ToLowerInvariant());
            if (entities.TryAdd(
                    key,
                    new ExtractedEntity(name, type, (dto.Description ?? string.Empty).Trim())))
            {
                added++;
            }
        }

        foreach (RelationshipDto dto in payload.Relationships ?? [])
        {
            string source = (dto.Source ?? string.Empty).Trim();
            string target = (dto.Target ?? string.Empty).Trim();
            string type = (dto.Type ?? string.Empty).Trim();
            if (source.Length == 0 || target.Length == 0 || type.Length == 0)
            {
                continue;
            }

            (string, string, string) key =
                (source.ToLowerInvariant(), target.ToLowerInvariant(), type.ToLowerInvariant());
            if (relationships.TryAdd(
                    key,
                    new ExtractedRelationship(
                        source,
                        target,
                        type,
                        (dto.Description ?? string.Empty).Trim(),
                        Sanitize(dto.Strength))))
            {
                added++;
            }
        }

        return added;
    }

    private static double Sanitize(double strength) =>
        double.IsNaN(strength) || double.IsInfinity(strength) || strength < 0
            ? 0
            : strength;

    private string BuildSystemPrompt()
    {
        string nodeTypes = string.Join(", ", GraphVocabularyCatalog.BaseNodeTypeNames);
        string relationTypes = string.Join(", ", GraphVocabularyCatalog.BaseRelationTypeNames);

        return $"""
            You are an expert knowledge-graph extraction engine. From the user's text,
            extract entities and the relationships between them.

            For each entity provide:
            - name: the entity's name in a concise canonical form.
            - type: a short lowercase category. Prefer one of these base types when they
              fit: {nodeTypes}. Only if none fits, introduce a new concise lowercase type.
            - description: a one-sentence description grounded strictly in the text.

            For each relationship between two extracted entities provide:
            - source, target: the 'name' of the two entities (must match an entity name).
            - type: a short lowercase relationship label. Prefer one of: {relationTypes}.
              Only if none fits, introduce a new concise lowercase label.
            - description: a one-sentence explanation grounded in the text.
            - strength: an integer from 1 to 10 for how explicit the relationship is.

            Rules:
            - Only extract information explicitly supported by the text; never invent.
            - Use the same 'name' spelling consistently for the same entity.
            - If nothing is found, return empty lists.
            """;
    }

    private const string GleaningPrompt =
        "Some entities or relationships may have been missed. Review the text again and " +
        "return ONLY the additional entities and relationships not already provided, in " +
        "the same format. If nothing is missing, return empty lists.";

    private sealed class ExtractionPayload
    {
        [JsonPropertyName("entities")]
        public List<EntityDto> Entities { get; set; } = [];

        [JsonPropertyName("relationships")]
        public List<RelationshipDto> Relationships { get; set; } = [];
    }

    private sealed class EntityDto
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }
    }

    private sealed class RelationshipDto
    {
        [JsonPropertyName("source")]
        public string? Source { get; set; }

        [JsonPropertyName("target")]
        public string? Target { get; set; }

        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }

        [JsonPropertyName("strength")]
        public double Strength { get; set; }
    }
}
