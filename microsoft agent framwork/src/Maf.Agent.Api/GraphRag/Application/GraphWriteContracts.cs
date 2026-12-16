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

    void AddNode(GraphNode node);

    void UpdateNode(GraphNode node);

    void RemoveNode(GraphNode node);

    void AddEdge(GraphEdge edge);

    void UpdateEdge(GraphEdge edge);

    void RemoveEdge(GraphEdge edge);

    void AddCommunity(GraphCommunity community);

    void UpdateCommunity(GraphCommunity community);

    void RemoveCommunity(GraphCommunity community);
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
