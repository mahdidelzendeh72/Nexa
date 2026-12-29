using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// نتیجهٔ استخراج را chunk-به-chunk به گره/یالِ دامنه نگاشت و از طریقِ
/// <see cref="IGraphWriteRepository"/> ثبت می‌کند. حالتِ resolve (گره‌ها و یال‌های
/// دیده‌شده) را درونِ یک سند cache می‌کند تا chunkهای بعدی همان موجودیت را دوباره
/// استفاده کنند و وزنِ یال‌های تکراری جمع شود. <c>SaveChanges</c> را صدا نمی‌زند.
/// </summary>
public sealed class GraphExtractionPersister(
    IGraphWriteRepository repository,
    TimeProvider timeProvider)
    : IGraphExtractionPersister
{
    private const string SourceType = "file";

    private readonly Dictionary<(string Label, string Type), GraphNode> _nodes = [];
    private readonly Dictionary<(Guid Source, Guid Target, string Type), GraphEdge> _edges = [];

    public int NodeCount => _nodes.Count;

    public int EdgeCount => _edges.Count;

    public void Reset()
    {
        _nodes.Clear();
        _edges.Clear();
    }

    public async Task PersistChunkAsync(
        Guid documentId,
        long chunkId,
        string sourceHash,
        GraphExtractionResult extraction,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(extraction);

        DateTimeOffset now = timeProvider.GetUtcNow();

        // نگاشتِ نام → گره برای resolve کردنِ سر/تهِ رابطه‌ها در همین chunk.
        Dictionary<string, GraphNode> byName = new(StringComparer.OrdinalIgnoreCase);

        foreach (ExtractedEntity entity in extraction.Entities)
        {
            GraphNode node = await ResolveNodeAsync(entity, now, cancellationToken);
            byName[entity.Name.Trim()] = node;
            AddSourceLink(GraphSourceLink.ForNode(
                node.Id,
                documentId,
                chunkId,
                SourceType,
                sourceHash,
                entity.Description,
                now));
        }

        foreach (ExtractedRelationship relationship in extraction.Relationships)
        {
            // رابطه‌ای که سر یا تهش جزوِ موجودیت‌های همین chunk نیست رد می‌شود.
            if (!byName.TryGetValue(relationship.Source.Trim(), out GraphNode? source) ||
                !byName.TryGetValue(relationship.Target.Trim(), out GraphNode? target) ||
                source.Id == target.Id)
            {
                continue;
            }

            GraphEdge edge = await ResolveEdgeAsync(
                source,
                target,
                relationship,
                now,
                cancellationToken);
            AddSourceLink(GraphSourceLink.ForEdge(
                edge.Id,
                documentId,
                chunkId,
                SourceType,
                sourceHash,
                relationship.Description,
                relationship.Strength,
                now));
        }
    }

    private async Task<GraphNode> ResolveNodeAsync(
        ExtractedEntity entity,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        NodeType type = NodeType.From(entity.Type);
        (string, string) key = (entity.Name.Trim().ToLowerInvariant(), type.Value);
        if (_nodes.TryGetValue(key, out GraphNode? cached))
        {
            return cached;
        }

        GraphNode? existing =
            await repository.FindNodeByNaturalKeyAsync(entity.Name, type, cancellationToken);
        if (existing is not null)
        {
            _nodes[key] = existing;
            return existing;
        }

        GraphNode created = GraphNode.Create(
            Guid.Empty,
            entity.Name,
            type,
            ConfidenceLabel.Extracted,
            now);
        repository.AddNode(created);
        _nodes[key] = created;
        return created;
    }

    private async Task<GraphEdge> ResolveEdgeAsync(
        GraphNode source,
        GraphNode target,
        ExtractedRelationship relationship,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        RelationType type = RelationType.From(relationship.Type);
        (Guid, Guid, string) key = (source.Id, target.Id, type.Value);

        if (_edges.TryGetValue(key, out GraphEdge? cached))
        {
            cached.Reweight(cached.Weight + relationship.Strength, now);
            repository.UpdateEdge(cached);
            return cached;
        }

        GraphEdge? existing = await repository.FindEdgeByEndpointsAsync(
            source.Id,
            target.Id,
            type,
            cancellationToken);
        if (existing is not null)
        {
            existing.Reweight(existing.Weight + relationship.Strength, now);
            repository.UpdateEdge(existing);
            _edges[key] = existing;
            return existing;
        }

        GraphEdge created = GraphEdge.Create(
            Guid.Empty,
            source.Id,
            target.Id,
            type,
            relationship.Strength,
            ConfidenceLabel.Extracted,
            now);
        repository.AddEdge(created);
        _edges[key] = created;
        return created;
    }

    private void AddSourceLink(GraphSourceLink link) => repository.AddSourceLink(link);
}
