namespace Maf.Agent.Api.GraphRag.Domain;

/// <summary>
/// خلاصهٔ تولیدشده برای یک جامعه، به‌همراه توکن مصرف‌شده و مدلِ سازنده. به‌عنوان یک
/// value object ذیلِ <see cref="GraphCommunity"/> نگه‌داری می‌شود.
/// </summary>
public sealed class CommunityReport
{
    public const int MaxTitleLength = 512;

    private CommunityReport()
    {
    }

    private CommunityReport(
        string title,
        string summary,
        string model,
        int tokenUsage,
        DateTimeOffset generatedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(summary);
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        ArgumentOutOfRangeException.ThrowIfNegative(tokenUsage);
        if (title.Length > MaxTitleLength)
        {
            throw new ArgumentException(
                $"A community report title cannot exceed {MaxTitleLength} characters.",
                nameof(title));
        }

        Title = title.Trim();
        Summary = summary.Trim();
        Model = model.Trim();
        TokenUsage = tokenUsage;
        GeneratedAt = generatedAt;
    }

    public string Title { get; private set; } = null!;
    public string Summary { get; private set; } = null!;
    public string Model { get; private set; } = null!;
    public int TokenUsage { get; private set; }
    public DateTimeOffset GeneratedAt { get; private set; }

    public static CommunityReport Create(
        string title,
        string summary,
        string model,
        int tokenUsage,
        DateTimeOffset generatedAt) =>
        new(title, summary, model, tokenUsage, generatedAt);
}
