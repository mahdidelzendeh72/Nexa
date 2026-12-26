using System.Text.Json.Serialization;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Microsoft.Extensions.AI;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// داورِ dedup بر پایهٔ LLM: دو گرهِ هم‌نوع (با برچسب و نام‌های مستعارشان) را به مدل می‌دهد
/// و با خروجیِ structured می‌پرسد آیا به یک موجودیتِ یکسان اشاره می‌کنند. با دقتِ بالا
/// طراحی شده: فقط با تأییدِ صریح <c>true</c> برمی‌گرداند و اگر مدل در دسترس نباشد یا پاسخ
/// نامعتبر باشد، محافظه‌کارانه <c>false</c> می‌دهد تا ادغامِ اشتباه رخ ندهد.
/// </summary>
public sealed class LlmGraphDuplicateAdjudicator(
    IChatClient? chatClient,
    ILogger<LlmGraphDuplicateAdjudicator> logger)
    : IGraphDuplicateAdjudicator
{
    private static readonly ChatOptions RequestOptions = new() { Temperature = 0f };

    public bool IsEnabled => chatClient is not null;

    public async Task<bool> AreSameEntityAsync(
        GraphNode left,
        GraphNode right,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);

        if (chatClient is null || left.Type != right.Type)
        {
            return false;
        }

        List<ChatMessage> messages =
        [
            new(ChatRole.System, SystemPrompt),
            new(ChatRole.User, BuildQuestion(left, right)),
        ];

        try
        {
            ChatResponse<AdjudicationPayload> response =
                await chatClient.GetResponseAsync<AdjudicationPayload>(
                    messages,
                    RequestOptions,
                    useJsonSchemaResponseFormat: true,
                    cancellationToken);
            if (!response.TryGetResult(out AdjudicationPayload? payload) || payload is null)
            {
                return false;
            }

            logger.LogDebug(
                "Dedup adjudication for '{Left}' vs '{Right}' ({Type}): {Same} ({Reason}).",
                left.Label,
                right.Label,
                left.Type.Value,
                payload.SameEntity,
                payload.Reason);

            return payload.SameEntity;
        }
        catch (Exception exception) when (
            exception is not OperationCanceledException ||
            !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                exception,
                "Dedup adjudication failed for '{Left}' vs '{Right}'; treating them as distinct.",
                left.Label,
                right.Label);
            return false;
        }
    }

    private static string BuildQuestion(GraphNode left, GraphNode right)
    {
        string leftAliases = FormatAliases(left);
        string rightAliases = FormatAliases(right);
        return $"""
            Type: {left.Type.Value}

            Entity A:
            - name: {left.Label}
            - aliases: {leftAliases}

            Entity B:
            - name: {right.Label}
            - aliases: {rightAliases}

            Do Entity A and Entity B refer to the exact same real-world entity?
            """;
    }

    private static string FormatAliases(GraphNode node) =>
        node.Aliases.Count == 0 ? "(none)" : string.Join(", ", node.Aliases);

    private const string SystemPrompt =
        """
        You decide whether two knowledge-graph entities of the same type are the exact
        same real-world entity (for example different spellings, abbreviations, or
        synonyms of one thing).

        Answer with:
        - same_entity: true ONLY if you are confident they are the same entity; otherwise false.
        - reason: a brief justification.

        Be conservative and precision-focused: if the names merely look similar, belong to
        related-but-distinct things, or you are uncertain, answer false. Never guess.
        """;

    private sealed class AdjudicationPayload
    {
        [JsonPropertyName("same_entity")]
        public bool SameEntity { get; set; }

        [JsonPropertyName("reason")]
        public string? Reason { get; set; }
    }
}
