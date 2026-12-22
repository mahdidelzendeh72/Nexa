using Maf.Agent.Api.GraphRag.Application;
using Microsoft.Extensions.Options;
using Neo4j.Driver;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// هنگام startup، constraint و index های پایهٔ Neo4j را می‌سازد تا <c>MERGE</c> روی id
/// درست و سریع باشد. همهٔ دستورها idempotent اند (<c>IF NOT EXISTS</c>). اگر Neo4j
/// هنوز بالا نیامده باشد، چند بار با backoff تلاش و در نهایت با هشدار عبور می‌کند تا
/// startup را متوقف نکند (Worker بعداً هم تلاش می‌کند و MERGE بدون constraint هم کار می‌کند).
/// </summary>
public sealed class Neo4jGraphSchemaInitializer(
    IDriver driver,
    IOptions<GraphRagNeo4jOptions> options,
    ILogger<Neo4jGraphSchemaInitializer> logger)
    : IHostedService
{
    private const int MaxAttempts = 5;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(3);

    private static readonly string[] Statements =
    [
        """
        CREATE CONSTRAINT graph_node_id IF NOT EXISTS
        FOR (n:GraphNode) REQUIRE n.id IS UNIQUE
        """,
        """
        CREATE INDEX graph_node_type IF NOT EXISTS
        FOR (n:GraphNode) ON (n.type)
        """,
        """
        CREATE INDEX graph_node_community IF NOT EXISTS
        FOR (n:GraphNode) ON (n.communityId)
        """,
    ];

    private readonly string _database = options.Value.Database;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                await ApplyAsync(cancellationToken);
                logger.LogInformation("Neo4j graph schema is ready.");
                return;
            }
            catch (Exception exception)
                when (exception is Neo4jException or IOException
                    && attempt < MaxAttempts
                    && !cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(
                    exception,
                    "Neo4j schema setup attempt {Attempt}/{MaxAttempts} failed; retrying.",
                    attempt,
                    MaxAttempts);
                await Task.Delay(RetryDelay, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(
                    exception,
                    "Neo4j schema setup failed after {MaxAttempts} attempts; continuing. "
                        + "MERGE will still work but without the uniqueness guarantee.",
                    MaxAttempts);
                return;
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task ApplyAsync(CancellationToken cancellationToken)
    {
        await using IAsyncSession session = driver.AsyncSession(
            configure => configure.WithDatabase(_database));
        foreach (string statement in Statements)
        {
            IResultCursor cursor = await session.RunAsync(statement);
            await cursor.ConsumeAsync();
        }
    }
}
