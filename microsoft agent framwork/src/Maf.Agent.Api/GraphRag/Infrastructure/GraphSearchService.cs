using System.Text;
using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Maf.Agent.Api.Knowledge.Application;
using Maf.Agent.Api.Knowledge.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// جست‌وجوی گراف در چهار حالت. هر حالت یک رشتهٔ context (محدود به
/// <see cref="MaxContextLength"/> کاراکتر) و citation (گره/چانک/سند) تولید می‌کند.
/// چانکِ اسناد از <see cref="KnowledgeChunk"/> و نگاشتِ گره↔چانک از
/// <see cref="GraphSourceLink.ChunkId"/> خوانده می‌شود؛ حالتِ معنایی از
/// <see cref="IKnowledgeRetriever"/> (embeddingِ همان مدلِ دانش) استفاده می‌کند.
/// </summary>
public sealed class GraphSearchService(
    ApplicationDbContext dbContext,
    IKnowledgeRetriever retriever)
    : IGraphSearchService
{
    private const int MaxContextLength = 1200;
    private const int TopCommunitiesForHybrid = 5;

    /// <summary>سقفِ طولِ context برای بخشِ جاری؛ در Hybrid برای هر بخش تازه می‌شود.</summary>
    private int _cap;

    public async Task<GraphSearchResult> SearchAsync(
        string query,
        GraphSearchMode mode,
        int limit,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(query);
        if (limit <= 0)
        {
            limit = 10;
        }

        StringBuilder context = new();
        CitationCollector citations = new();

        switch (mode)
        {
            case GraphSearchMode.Local:
                await LocalAsync(query, limit, context, citations, cancellationToken);
                break;
            case GraphSearchMode.Semantic:
                await SemanticAsync(query, limit, context, citations, cancellationToken);
                break;
            case GraphSearchMode.Global:
                await GlobalAsync(query, maxCommunities: null, context, citations, cancellationToken);
                break;
            case GraphSearchMode.Hybrid:
                await GlobalAsync(query, TopCommunitiesForHybrid, context, citations, cancellationToken);
                await LocalAsync(query, limit, context, citations, cancellationToken);
                await SemanticAsync(query, limit, context, citations, cancellationToken);
                break;
        }

        return new GraphSearchResult(
            query,
            mode,
            context.ToString().Trim(),
            citations.Build());
    }

    private async Task LocalAsync(
        string query,
        int limit,
        StringBuilder context,
        CitationCollector citations,
        CancellationToken cancellationToken)
    {
        _cap = context.Length + MaxContextLength;
        string pattern = $"%{EscapeLike(query)}%";

        List<Guid> byLabel = await dbContext.GraphNodes
            .AsNoTracking()
            .Where(node => node.MergedIntoId == null && EF.Functions.ILike(node.Label, pattern))
            .Select(node => node.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);

        List<Guid> byDescription = await dbContext.GraphSourceLinks
            .AsNoTracking()
            .Where(link => link.EntityKind == GraphEntityKind.Node
                && link.Snippet != null
                && EF.Functions.ILike(link.Snippet, pattern))
            .Select(link => link.EntityId)
            .Distinct()
            .Take(limit)
            .ToListAsync(cancellationToken);

        Guid[] candidateIds = [.. new HashSet<Guid>([.. byLabel, .. byDescription])];
        if (candidateIds.Length == 0)
        {
            return;
        }

        Dictionary<Guid, string> labels = await dbContext.GraphNodes
            .AsNoTracking()
            .Where(node => candidateIds.Contains(node.Id))
            .ToDictionaryAsync(node => node.Id, node => node.Label, cancellationToken);

        context.AppendLine("## گره‌های مرتبط");
        await AppendNodeChunksAsync(candidateIds, labels, context, citations, cancellationToken);
    }

    private async Task SemanticAsync(
        string query,
        int limit,
        StringBuilder context,
        CitationCollector citations,
        CancellationToken cancellationToken)
    {
        _cap = context.Length + MaxContextLength;
        KnowledgeSearchResponse response =
            await retriever.SearchAsync(query, limit, cancellationToken);
        if (response.Results.Count == 0)
        {
            return;
        }

        context.AppendLine("## چانک‌های معنایی");

        long[] chunkIds = [.. response.Results.Select(result => result.ChunkId)];

        // گره‌های متناظرِ این چانک‌ها را برای glow به citation اضافه می‌کنیم. برخی چانک‌ها
        // ممکن است فقط به یک یال وصل باشند؛ در آن صورت دو سرِ آن یال را گره می‌گیریم.
        List<GraphSourceLink> links = await dbContext.GraphSourceLinks
            .AsNoTracking()
            .Where(link => link.ChunkId != null && chunkIds.Contains(link.ChunkId.Value))
            .ToListAsync(cancellationToken);

        HashSet<Guid> nodeIds =
        [
            .. links
                .Where(link => link.EntityKind == GraphEntityKind.Node)
                .Select(link => link.EntityId),
        ];

        Guid[] edgeIds =
        [
            .. links
                .Where(link => link.EntityKind == GraphEntityKind.Edge)
                .Select(link => link.EntityId)
                .Distinct(),
        ];
        if (edgeIds.Length > 0)
        {
            List<GraphEdge> edges = await dbContext.GraphEdges
                .AsNoTracking()
                .Where(edge => edgeIds.Contains(edge.Id))
                .ToListAsync(cancellationToken);
            foreach (GraphEdge edge in edges)
            {
                nodeIds.Add(edge.SourceNodeId);
                nodeIds.Add(edge.TargetNodeId);
            }
        }

        if (nodeIds.Count > 0)
        {
            Guid[] ids = [.. nodeIds];
            Dictionary<Guid, string> labels = await dbContext.GraphNodes
                .AsNoTracking()
                .Where(node => node.MergedIntoId == null && ids.Contains(node.Id))
                .ToDictionaryAsync(node => node.Id, node => node.Label, cancellationToken);
            foreach (KeyValuePair<Guid, string> label in labels)
            {
                citations.AddNode(label.Key, label.Value);
            }
        }

        foreach (KnowledgeSearchResult result in response.Results)
        {
            citations.AddChunk(result.ChunkId, result.DocumentId);
            citations.AddDocument(result.DocumentId, result.FileName);
            if (!AppendSnippet(context, result.FileName, result.Content))
            {
                break;
            }
        }
    }

    /// <summary>
    /// جوامع‌محور: عنوان و خلاصهٔ جوامع را به context می‌افزاید و همان جوامع را به
    /// citation اضافه می‌کند (بدونِ چانک). در Hybrid فقط <paramref name="maxCommunities"/>
    /// جامعهٔ برتر لحاظ می‌شود؛ در Global خالص (<paramref name="maxCommunities"/> = null)
    /// همهٔ جوامع تا سقفِ context.
    /// </summary>
    private async Task GlobalAsync(
        string query,
        int? maxCommunities,
        StringBuilder context,
        CitationCollector citations,
        CancellationToken cancellationToken)
    {
        _cap = context.Length + MaxContextLength;
        List<GraphCommunity> communities = await dbContext.GraphCommunities
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        // جوامعِ منطبق با پرسش اول، سپس بقیه بر اساس تعداد عضو.
        List<GraphCommunity> ordered =
        [
            .. communities
                .Where(community => community.Report is not null)
                .OrderByDescending(community =>
                    Contains(community.Report!.Title, query)
                    || Contains(community.Report!.Summary, query))
                .ThenByDescending(community => community.MemberNodeIds.Count),
        ];

        if (maxCommunities is int max)
        {
            ordered = [.. ordered.Take(max)];
        }

        if (ordered.Count == 0)
        {
            return;
        }

        context.AppendLine("## جوامع");
        foreach (GraphCommunity community in ordered)
        {
            if (context.Length >= _cap)
            {
                return;
            }

            string title = community.Report?.Title ?? "جامعه";
            bool more = AppendSnippet(context, $"جامعه: {title}", community.Report?.Summary ?? string.Empty);
            citations.AddCommunity(community.Id, title);
            if (!more)
            {
                return;
            }
        }
    }

    /// <summary>
    /// چانکِ اسنادِ گره‌های داده‌شده را به context می‌افزاید و citationِ گره/چانک/سند را
    /// جمع می‌کند. وقتی بودجهٔ کاراکتر پر شود، افزودن متوقف می‌شود (اما citation کامل می‌ماند).
    /// </summary>
    private async Task AppendNodeChunksAsync(
        IReadOnlyCollection<Guid> nodeIds,
        IReadOnlyDictionary<Guid, string> labels,
        StringBuilder context,
        CitationCollector citations,
        CancellationToken cancellationToken)
    {
        Guid[] ids = [.. nodeIds];

        List<GraphSourceLink> links = await dbContext.GraphSourceLinks
            .AsNoTracking()
            .Where(link => link.EntityKind == GraphEntityKind.Node && ids.Contains(link.EntityId))
            .ToListAsync(cancellationToken);

        foreach (Guid nodeId in ids)
        {
            citations.AddNode(nodeId, labels.GetValueOrDefault(nodeId, "?"));
        }

        long[] chunkIds =
        [
            .. links.Where(link => link.ChunkId != null)
                .Select(link => link.ChunkId!.Value)
                .Distinct(),
        ];

        Dictionary<long, KnowledgeChunk> chunks = chunkIds.Length == 0
            ? []
            : await dbContext.KnowledgeChunks
                .AsNoTracking()
                .Where(chunk => chunkIds.Contains(chunk.Id))
                .ToDictionaryAsync(chunk => chunk.Id, cancellationToken);

        Dictionary<Guid, string> documentNames =
            await LoadDocumentNamesAsync(links.Select(link => link.DocumentId), cancellationToken);

        foreach (GraphSourceLink link in links)
        {
            citations.AddDocument(link.DocumentId, documentNames.GetValueOrDefault(link.DocumentId, "?"));
            if (link.ChunkId is not { } chunkId)
            {
                continue;
            }

            citations.AddChunk(chunkId, link.DocumentId);

            string text = chunks.TryGetValue(chunkId, out KnowledgeChunk? chunk)
                ? chunk.Content
                : link.Snippet ?? string.Empty;
            string heading = labels.GetValueOrDefault(link.EntityId, documentNames.GetValueOrDefault(link.DocumentId, "?"));
            if (!AppendSnippet(context, heading, text))
            {
                return;
            }
        }
    }

    private async Task<Dictionary<Guid, string>> LoadDocumentNamesAsync(
        IEnumerable<Guid> documentIds,
        CancellationToken cancellationToken)
    {
        Guid[] unique = [.. documentIds.Distinct()];
        if (unique.Length == 0)
        {
            return [];
        }

        return await dbContext.KnowledgeDocuments
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(document => unique.Contains(document.Id))
            .ToDictionaryAsync(
                document => document.Id,
                document => document.FileName,
                cancellationToken);
    }

    /// <summary>
    /// یک قطعه را با عنوان به context می‌افزاید و true برمی‌گرداند؛ اگر بودجهٔ کاراکتر پر
    /// باشد چیزی نمی‌افزاید و false برمی‌گرداند تا حلقه متوقف شود.
    /// </summary>
    private bool AppendSnippet(StringBuilder context, string heading, string body)
    {
        if (context.Length >= _cap)
        {
            return false;
        }

        string trimmedBody = body.Trim();
        if (trimmedBody.Length == 0)
        {
            return true;
        }

        int remaining = _cap - context.Length;
        if (trimmedBody.Length > remaining)
        {
            trimmedBody = trimmedBody[..Math.Max(0, remaining)];
        }

        context.Append("- ").Append(heading).Append(": ").AppendLine(trimmedBody);
        return context.Length < _cap;
    }

    private static bool Contains(string? value, string query) =>
        value is not null && value.Contains(query, StringComparison.OrdinalIgnoreCase);

    private static string EscapeLike(string value) => value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("%", "\\%", StringComparison.Ordinal)
        .Replace("_", "\\_", StringComparison.Ordinal);

    /// <summary>جمع‌کنندهٔ citation با حذفِ تکراری بر اساس شناسه.</summary>
    private sealed class CitationCollector
    {
        private readonly Dictionary<Guid, GraphNodeCitation> _nodes = [];
        private readonly Dictionary<long, GraphChunkCitation> _chunks = [];
        private readonly Dictionary<Guid, GraphDocumentCitation> _documents = [];
        private readonly Dictionary<Guid, GraphCommunityCitation> _communities = [];

        public void AddNode(Guid id, string label) =>
            _nodes.TryAdd(id, new GraphNodeCitation(id, label));

        public void AddChunk(long chunkId, Guid documentId) =>
            _chunks.TryAdd(chunkId, new GraphChunkCitation(chunkId, documentId));

        public void AddDocument(Guid id, string name) =>
            _documents.TryAdd(id, new GraphDocumentCitation(id, name));

        public void AddCommunity(Guid id, string title) =>
            _communities.TryAdd(id, new GraphCommunityCitation(id, title));

        public GraphSearchCitations Build() =>
            new(
                [.. _nodes.Values],
                [.. _chunks.Values],
                [.. _documents.Values],
                [.. _communities.Values]);
    }
}
