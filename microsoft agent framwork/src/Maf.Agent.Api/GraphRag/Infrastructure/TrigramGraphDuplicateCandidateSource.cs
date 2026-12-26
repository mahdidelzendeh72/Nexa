using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

/// <summary>
/// کاندیدهای ادغام را با شباهتِ trigram (pg_trgm) می‌یابد: گره‌های هم‌نوعِ غیرِادغام‌شده‌ای
/// که شباهتِ برچسبشان با گرهِ ورودی از آستانه بیشتر است. پرس‌وجو از indexِ GIN trigram
/// روی <c>Label</c> بهره می‌برد و نتیجه بر اساسِ شباهتِ نزولی و محدود به سقفِ تنظیمات است.
/// </summary>
public sealed class TrigramGraphDuplicateCandidateSource(
    ApplicationDbContext dbContext,
    IOptions<GraphDedupOptions> options)
    : IGraphDuplicateCandidateSource
{
    private readonly GraphDedupOptions _options = options.Value;

    public async Task<IReadOnlyList<GraphNode>> FindCandidatesAsync(
        GraphNode node,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(node);

        string label = node.Label;
        double threshold = _options.SimilarityThreshold;

        return await dbContext.GraphNodes
            .Where(candidate =>
                candidate.Id != node.Id &&
                candidate.MergedIntoId == null &&
                candidate.Type == node.Type &&
                EF.Functions.TrigramsSimilarity(candidate.Label, label) >= threshold)
            .OrderByDescending(candidate =>
                EF.Functions.TrigramsSimilarity(candidate.Label, label))
            .Take(_options.MaxCandidatesPerNode)
            .ToListAsync(cancellationToken);
    }
}
