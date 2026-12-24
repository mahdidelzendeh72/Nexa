using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// سهمِ یک سند را از گراف برمی‌دارد. ترتیب: اول یال‌ها (کم‌کردنِ وزن یا حذفِ یالِ یتیم)،
/// بعد گره‌ها (حذفِ گرهِ یتیم)، و در پایان provenanceهای خودِ سند. یک گره/یال فقط وقتی
/// یتیم است که هیچ سندِ دیگری به آن provenance نداشته باشد.
/// <para>
/// نکتهٔ ناوردا: persister برای هر رابطه در همان چانک برای هر دو سرِ آن هم گره‌لینک
/// می‌سازد؛ پس اگر گره‌ای یتیم شود، همهٔ یال‌های متصلش هم فقط به همین سند وابسته‌اند و
/// در حلقهٔ یال‌ها حذف شده‌اند. برای همین حذفِ گره نیازی به آبشارِ جداگانهٔ یال ندارد.
/// </para>
/// </summary>
public sealed class GraphDocumentCleanupService(
    IGraphWriteRepository repository,
    IGraphUnitOfWork unitOfWork,
    TimeProvider timeProvider)
    : IGraphDocumentCleaner
{
    public async Task CleanupAsync(Guid documentId, CancellationToken cancellationToken)
    {
        IReadOnlyList<GraphSourceLink> documentLinks =
            await repository.GetSourceLinksByDocumentAsync(documentId, cancellationToken);
        if (documentLinks.Count == 0)
        {
            return;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();

        foreach (IGrouping<Guid, GraphSourceLink> edgeGroup in documentLinks
            .Where(link => link.EntityKind == GraphEntityKind.Edge)
            .GroupBy(link => link.EntityId))
        {
            await CleanupEdgeAsync(edgeGroup, documentId, now, cancellationToken);
        }

        foreach (IGrouping<Guid, GraphSourceLink> nodeGroup in documentLinks
            .Where(link => link.EntityKind == GraphEntityKind.Node)
            .GroupBy(link => link.EntityId))
        {
            await CleanupNodeAsync(nodeGroup.Key, documentId, cancellationToken);
        }

        foreach (GraphSourceLink link in documentLinks)
        {
            repository.RemoveSourceLink(link);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task CleanupEdgeAsync(
        IGrouping<Guid, GraphSourceLink> edgeGroup,
        Guid documentId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        GraphEdge? edge = await repository.FindEdgeAsync(edgeGroup.Key, cancellationToken);
        if (edge is null)
        {
            return;
        }

        int otherDocuments = await repository.CountOtherDocumentSourceLinksAsync(
            GraphEntityKind.Edge,
            edgeGroup.Key,
            documentId,
            cancellationToken);
        if (otherDocuments == 0)
        {
            repository.RemoveEdge(edge);
            return;
        }

        double removedStrength = edgeGroup.Sum(link => link.Strength);
        edge.Reweight(Math.Max(0d, edge.Weight - removedStrength), now);
        repository.UpdateEdge(edge);
    }

    private async Task CleanupNodeAsync(
        Guid nodeId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        GraphNode? node = await repository.FindNodeAsync(nodeId, cancellationToken);
        if (node is null)
        {
            return;
        }

        int otherDocuments = await repository.CountOtherDocumentSourceLinksAsync(
            GraphEntityKind.Node,
            nodeId,
            documentId,
            cancellationToken);
        if (otherDocuments == 0)
        {
            repository.RemoveNode(node);
        }
    }
}
