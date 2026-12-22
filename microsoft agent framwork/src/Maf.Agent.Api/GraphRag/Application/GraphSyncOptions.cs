namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// تنظیماتِ Sync Worker که Outbox را به Neo4j پروجکت می‌کند.
/// </summary>
public sealed class GraphSyncOptions
{
    public const string SectionName = "GraphRag:Sync";

    /// <summary>فاصلهٔ هر چرخهٔ poll کردنِ Outbox.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>بیشینهٔ رکوردهایی که در هر چرخه پردازش می‌شوند.</summary>
    public int BatchSize { get; set; } = 100;

    /// <summary>بیشینهٔ تلاش برای هر رکورد پیش از اینکه شکست‌خورده باقی بماند.</summary>
    public int MaxAttempts { get; set; } = 5;

    /// <summary>کمینه فاصله پیش از تلاشِ دوبارهٔ یک رکوردِ شکست‌خورده.</summary>
    public TimeSpan RetryDelay { get; set; } = TimeSpan.FromSeconds(30);
}
