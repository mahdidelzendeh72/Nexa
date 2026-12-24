using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.GraphRag.Application;

/// <summary>
/// مسیرِ نوشتنِ گراف روی Postgres (منبعِ حقیقت). هر متدِ تغییردهنده علاوه بر ثبتِ
/// تغییرِ aggregate، یک رکوردِ <see cref="GraphSyncOutboxEntry"/> متناظر صف می‌کند تا
/// همان تغییر به Neo4j سینک شود. برای آپدیت، ابتدا موجودیت را با متدهای
/// <c>FindAsync</c> بارگذاری کن، با متدهای دامنه تغییرش بده و سپس متدِ <c>Update</c>
/// را صدا بزن تا Outbox صف شود. درج و حذفِ واقعی تنها با
/// <see cref="IGraphUnitOfWork.SaveChangesAsync"/> اتمی می‌شود.
/// </summary>
public interface IGraphWriteRepository
{
    Task<GraphNode?> FindNodeAsync(Guid id, CancellationToken cancellationToken);

    Task<GraphEdge?> FindEdgeAsync(Guid id, CancellationToken cancellationToken);

    Task<GraphCommunity?> FindCommunityAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>گره را با کلیدِ طبیعی (Label به‌صورتِ case-insensitive + Type) می‌یابد.</summary>
    Task<GraphNode?> FindNodeByNaturalKeyAsync(
        string label,
        NodeType type,
        CancellationToken cancellationToken);

    /// <summary>یال را با کلیدِ طبیعی (مبدأ + مقصد + نوع) می‌یابد.</summary>
    Task<GraphEdge?> FindEdgeByEndpointsAsync(
        Guid sourceNodeId,
        Guid targetNodeId,
        RelationType type,
        CancellationToken cancellationToken);

    void AddNode(GraphNode node);

    void UpdateNode(GraphNode node);

    void RemoveNode(GraphNode node);

    void AddEdge(GraphEdge edge);

    void UpdateEdge(GraphEdge edge);

    void RemoveEdge(GraphEdge edge);

    void AddCommunity(GraphCommunity community);

    void UpdateCommunity(GraphCommunity community);

    void RemoveCommunity(GraphCommunity community);

    /// <summary>
    /// یک رکوردِ provenance ثبت می‌کند. برخلافِ گره/یال، این رکورد به Neo4j سینک نمی‌شود
    /// و تنها در Postgres (منشأ و چرخهٔ عمر) نگه داشته می‌شود؛ پس Outbox صف نمی‌کند.
    /// </summary>
    void AddSourceLink(GraphSourceLink link);

    /// <summary>همهٔ provenanceهای یک سند را می‌آورد (برای پاک‌سازیِ سهمِ سند).</summary>
    Task<IReadOnlyList<GraphSourceLink>> GetSourceLinksByDocumentAsync(
        Guid documentId,
        CancellationToken cancellationToken);

    /// <summary>
    /// شمارِ provenanceهای یک موجودیت (گره/یال) که از سندی غیر از سندِ داده‌شده آمده‌اند؛
    /// اگر صفر باشد یعنی آن موجودیت فقط به همین سند وابسته است و یتیم می‌شود.
    /// </summary>
    Task<int> CountOtherDocumentSourceLinksAsync(
        GraphEntityKind entityKind,
        Guid entityId,
        Guid documentId,
        CancellationToken cancellationToken);

    /// <summary>یک رکوردِ provenance را حذف می‌کند (بدونِ Outbox).</summary>
    void RemoveSourceLink(GraphSourceLink link);
}

/// <summary>
/// مرزِ تراکنش برای مسیرِ نوشتنِ گراف. چون تغییراتِ گراف و رکوردهای Outbox در همان
/// <c>ApplicationDbContext</c> ردیابی می‌شوند، یک فراخوانی هر دو را در یک تراکنشِ
/// ضمنیِ اتمی commit می‌کند.
/// </summary>
public interface IGraphUnitOfWork
{
    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>
/// سهمِ یک سند را از گراف پاک می‌کند: وزنِ یال‌ها را به‌اندازهٔ strengthِ سند کم می‌کند،
/// گره/یالی که دیگر هیچ سندی به آن وابسته نیست را حذف می‌کند و provenanceهای سند را
/// برمی‌دارد. حذف‌ها به Neo4j هم سینک می‌شوند. هنگامِ حذف یا تغییرِ محتوای سند استفاده
/// می‌شود.
/// </summary>
public interface IGraphDocumentCleaner
{
    Task CleanupAsync(Guid documentId, CancellationToken cancellationToken);
}
