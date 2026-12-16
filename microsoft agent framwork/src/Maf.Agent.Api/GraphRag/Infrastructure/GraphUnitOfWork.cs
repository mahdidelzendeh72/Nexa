using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Application;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// مرزِ تراکنشِ مسیرِ نوشتنِ گراف. یک <c>SaveChangesAsync</c> هم تغییراتِ گراف و هم
/// رکوردهای Outbox را که روی همان <see cref="ApplicationDbContext"/> ردیابی شده‌اند،
/// در یک تراکنشِ ضمنیِ اتمی ذخیره می‌کند.
/// </summary>
public sealed class GraphUnitOfWork(ApplicationDbContext dbContext) : IGraphUnitOfWork
{
    public Task SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
