namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// تنظیماتِ اتصال به Neo4j (سمتِ خواندن/گرافِ طراحیِ دو دیتابیسی). مقادیرِ
/// غیرمحرمانه در appsettings و رمز در پیکربندیِ محیط/کاربر قرار می‌گیرد.
/// </summary>
public sealed class GraphRagNeo4jOptions
{
    public const string SectionName = "GraphRag:Neo4j";

    /// <summary>آدرس bolt، مثلاً <c>bolt://localhost:7687</c>.</summary>
    public string Uri { get; set; } = "bolt://localhost:7687";

    public string Username { get; set; } = "neo4j";

    public string Password { get; set; } = string.Empty;

    /// <summary>نام دیتابیسِ هدف در Neo4j.</summary>
    public string Database { get; set; } = "neo4j";
}
