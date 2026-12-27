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

    /// <summary>همهٔ جامعه‌ها را tracked می‌آورد (برای تطبیق در reconciliation).</summary>
    Task<IReadOnlyList<GraphCommunity>> GetCommunitiesAsync(CancellationToken cancellationToken);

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

    /// <summary>
    /// حذفِ گره را فقط در projectionِ Neo4j صف می‌کند (DETACH DELETE) و رکوردِ Postgres را
    /// نگه می‌دارد. برای گرهِ merged است که در منبعِ حقیقت به‌شکلِ tombstone (با
    /// <see cref="GraphNode.MergedIntoId"/>) می‌ماند ولی نباید در read model دیده شود؛
    /// DETACH DELETE رابطه‌های یتیمِ قدیمیِ متصل به آن گره را هم در Neo4j پاک می‌کند.
    /// </summary>
    void ProjectNodeDeletion(GraphNode node);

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

    /// <summary>provenanceهای یک موجودیت (گره/یال) را می‌آورد (برای انتقال در dedup).</summary>
    Task<IReadOnlyList<GraphSourceLink>> GetSourceLinksByEntityAsync(
        GraphEntityKind entityKind,
        Guid entityId,
        CancellationToken cancellationToken);

    /// <summary>همهٔ یال‌هایی که یک سرِ آن‌ها این گره است (برای repoint در dedup).</summary>
    Task<IReadOnlyList<GraphEdge>> GetIncidentEdgesAsync(
        Guid nodeId,
        CancellationToken cancellationToken);

    /// <summary>
    /// شمارِ گره‌هایی که از قبل در این گره ادغام شده‌اند (یعنی این گره چقدر «canonicalِ
    /// جاافتاده» است). در انتخابِ canonical استفاده می‌شود تا گرهِ جاافتاده به‌جای تبدیل
    /// به tombstone، همان canonical بماند.
    /// </summary>
    Task<int> CountNodesMergedIntoAsync(Guid canonicalId, CancellationToken cancellationToken);

    /// <summary>
    /// گره‌های tombstoneی که <see cref="GraphNode.MergedIntoId"/>شان این گره است را می‌آورد.
    /// هنگامِ ادغامِ یک canonicalِ جاافتاده در گرهِ دیگر، این‌ها را به canonicalِ نهایی
    /// redirect می‌کنیم تا عمقِ زنجیرهٔ ادغام همیشه یک بماند. ردیف‌ها tracked برمی‌گردند.
    /// </summary>
    Task<IReadOnlyList<GraphNode>> GetNodesMergedIntoAsync(
        Guid canonicalId,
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

/// <summary>
/// یک گرهِ تکراری را در یک گرهِ متعارف (canonical) ادغام می‌کند: aliasها و confidence را
/// جذب می‌کند، یال‌های متصل به تکراری را به متعارف repoint و یال‌های هم‌کلید را ادغام
/// (جمعِ وزن) می‌کند، provenance را منتقل و گرهِ تکراری را به‌عنوان merged نشانه‌گذاری
/// می‌کند (به‌شکلِ tombstone با <see cref="GraphNode.MergedIntoId"/> می‌ماند). همهٔ
/// تغییراتِ گره/یال به Neo4j سینک می‌شوند.
/// </summary>
public interface IGraphNodeMerger
{
    Task MergeAsync(Guid canonicalId, Guid duplicateId, CancellationToken cancellationToken);
}
