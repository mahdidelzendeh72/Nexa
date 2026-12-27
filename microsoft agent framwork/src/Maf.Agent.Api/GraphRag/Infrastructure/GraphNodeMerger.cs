using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// گرهِ تکراری را در گرهِ متعارف ادغام می‌کند. ترتیب: (۱) جذبِ alias/confidence،
/// (۲) انتقالِ provenanceِ گره، (۳) repoint یا ادغامِ یال‌های متصل به تکراری،
/// (۴) نشانه‌گذاریِ تکراری به‌عنوان merged. گرهِ تکراری حذف نمی‌شود بلکه به‌شکلِ
/// tombstone (با <see cref="GraphNode.MergedIntoId"/>) می‌ماند تا نسب (lineage) حفظ شود
/// و همان رکورد به Neo4j سینک شود.
/// </summary>
public sealed class GraphNodeMerger(
    IGraphWriteRepository repository,
    IGraphUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : IGraphNodeMerger
{
    public async Task MergeAsync(
        Guid canonicalId,
        Guid duplicateId,
        CancellationToken cancellationToken)
    {
        if (canonicalId == duplicateId)
        {
            return;
        }

        GraphNode? canonical = await repository.FindNodeAsync(canonicalId, cancellationToken);
        GraphNode? duplicate = await repository.FindNodeAsync(duplicateId, cancellationToken);
        if (canonical is null || duplicate is null || canonical.IsMerged || duplicate.IsMerged)
        {
            return;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();

        // ۱. جذبِ برچسب/alias و ارتقای confidence در گرهِ متعارف.
        canonical.Absorb(duplicate, now);

        // ۲. انتقالِ provenanceِ گرهِ تکراری به متعارف.
        IReadOnlyList<GraphSourceLink> nodeLinks = await repository.GetSourceLinksByEntityAsync(
            GraphEntityKind.Node,
            duplicateId,
            cancellationToken);
        foreach (GraphSourceLink link in nodeLinks)
        {
            link.ReassignEntity(canonicalId);
        }

        // ۳. یال‌های متصل به تکراری را به متعارف منتقل یا در یالِ هم‌کلید ادغام کن.
        IReadOnlyList<GraphEdge> edges =
            await repository.GetIncidentEdgesAsync(duplicateId, cancellationToken);
        foreach (GraphEdge edge in edges)
        {
            await RepointEdgeAsync(edge, canonicalId, duplicateId, now, cancellationToken);
        }

        // ۴. تکراری را به‌عنوان merged نشانه بزن. در Postgres به‌شکلِ tombstone می‌ماند،
        // ولی از read modelِ Neo4j حذف می‌شود (DETACH DELETE رابطه‌های یتیمِ قدیمی را هم پاک
        // می‌کند). چون این مرحله پس از repointِ یال‌ها صف می‌شود، یال‌های منتقل‌شده روی
        // گرهِ متعارف از قبل ساخته شده‌اند و سالم می‌مانند.
        duplicate.MergeInto(canonical, now);

        // ۵. تخت‌کردنِ زنجیره: اگر خودِ تکراری قبلاً canonicalِ چند گرهِ دیگر بوده، آن
        // tombstoneها را مستقیم به canonicalِ نهایی redirect کن تا عمقِ ادغام همیشه یک
        // بماند (B→A و حالا A→C ⇒ B مستقیم به C). این گره‌ها از قبل از Neo4j حذف شده‌اند،
        // پس فقط Postgres را آپدیت می‌کنیم: صرفاً mutate روی موجودیتِ tracked بدونِ
        // UpdateNode/outbox تا دوباره در read model ظاهر نشوند.
        IReadOnlyList<GraphNode> dependents =
            await repository.GetNodesMergedIntoAsync(duplicateId, cancellationToken);
        foreach (GraphNode dependent in dependents)
        {
            dependent.RedirectMergeTarget(canonical, now);
        }

        repository.UpdateNode(canonical);
        repository.ProjectNodeDeletion(duplicate);

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task RepointEdgeAsync(
        GraphEdge edge,
        Guid canonicalId,
        Guid duplicateId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        Guid newSource = edge.SourceNodeId == duplicateId ? canonicalId : edge.SourceNodeId;
        Guid newTarget = edge.TargetNodeId == duplicateId ? canonicalId : edge.TargetNodeId;

        // پس از ادغام دو سرِ یال یکی می‌شود → یالِ خودحلقه بی‌معناست؛ حذفش کن.
        if (newSource == newTarget)
        {
            await RemoveEdgeWithLinksAsync(edge, cancellationToken);
            return;
        }

        GraphEdge? existing = await repository.FindEdgeByEndpointsAsync(
            newSource,
            newTarget,
            edge.Type,
            cancellationToken);
        if (existing is not null && existing.Id != edge.Id)
        {
            // یالِ هم‌کلید از قبل هست: وزن‌ها را جمع، provenance را منتقل و یالِ تکراری را حذف کن.
            existing.Reweight(existing.Weight + edge.Weight, now);
            repository.UpdateEdge(existing);

            IReadOnlyList<GraphSourceLink> edgeLinks = await repository.GetSourceLinksByEntityAsync(
                GraphEntityKind.Edge,
                edge.Id,
                cancellationToken);
            foreach (GraphSourceLink link in edgeLinks)
            {
                link.ReassignEntity(existing.Id);
            }

            repository.RemoveEdge(edge);
            return;
        }

        if (edge.SourceNodeId == duplicateId)
        {
            edge.RepointSource(canonicalId, now);
        }

        if (edge.TargetNodeId == duplicateId)
        {
            edge.RepointTarget(canonicalId, now);
        }

        repository.UpdateEdge(edge);
    }

    private async Task RemoveEdgeWithLinksAsync(
        GraphEdge edge,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<GraphSourceLink> edgeLinks = await repository.GetSourceLinksByEntityAsync(
            GraphEntityKind.Edge,
            edge.Id,
            cancellationToken);
        foreach (GraphSourceLink link in edgeLinks)
        {
            repository.RemoveSourceLink(link);
        }

        repository.RemoveEdge(edge);
    }
}
