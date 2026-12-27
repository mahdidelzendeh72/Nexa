using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Microsoft.Extensions.Options;

namespace Maf.Agent.Api.GraphRag.Infrastructure.Communities;

/// <summary>
/// خوشه‌های خامِ detector را با جامعه‌های موجود تطبیق می‌دهد و با حفظِ شناسهٔ پایدار ذخیره
/// می‌کند. تطبیق بر اساسِ بیشترین هم‌پوشانیِ اعضا (Jaccard) و به‌شکلِ حریصانهٔ یک‌به‌یک و
/// قطعی است. خوشهٔ منطبق همان شناسه را نگه می‌دارد و اعضایش به‌روز می‌شود؛ خوشهٔ بی‌منطبق
/// جامعهٔ جدید می‌شود؛ جامعهٔ بی‌منطبق حذف می‌شود. report فقط برای جامعه‌های نو یا
/// جامعه‌هایی که churnِ اعضایشان از آستانه گذشته بازسازی می‌شود.
/// </summary>
public sealed class GraphCommunityReconciler(
    IGraphWriteRepository repository,
    IGraphUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IOptions<GraphCommunityOptions> options)
    : IGraphCommunityReconciler
{
    private readonly GraphCommunityOptions _options = options.Value;

    public async Task<GraphCommunityReconciliationResult> ReconcileAsync(
        IReadOnlyList<IReadOnlyList<Guid>> clusters,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(clusters);
        DateTimeOffset now = timeProvider.GetUtcNow();

        // همهٔ خوشه‌ها (حتی تک‌عضوی) جامعه می‌شوند و شناسه می‌گیرند؛ تصمیمِ «با LLM یا بدونِ
        // LLM» در تولیدِ report گرفته می‌شود، نه این‌جا.
        List<HashSet<Guid>> newClusters =
            [.. clusters.Select(cluster => cluster.ToHashSet())];

        // جامعه‌های موجود به‌ترتیبِ شناسه (قطعی‌بودنِ تطبیق).
        List<GraphCommunity> existing =
        [
            .. (await repository.GetCommunitiesAsync(cancellationToken))
                .OrderBy(community => community.Id),
        ];
        List<HashSet<Guid>> existingMembers =
            [.. existing.Select(community => community.MemberNodeIds.ToHashSet())];

        (int[] clusterToExisting, int[] existingToCluster) =
            Match(newClusters, existingMembers);

        var reportTargets = new List<Guid>();
        int created = 0;
        int updated = 0;
        int removed = 0;
        int unchanged = 0;

        for (int i = 0; i < newClusters.Count; i++)
        {
            HashSet<Guid> members = newClusters[i];
            int matched = clusterToExisting[i];

            if (matched < 0)
            {
                GraphCommunity community = GraphCommunity.Create(Guid.Empty, now);
                foreach (Guid member in members.OrderBy(id => id))
                {
                    community.AddMember(member, now);
                }

                repository.AddCommunity(community);
                reportTargets.Add(community.Id);
                created++;
                continue;
            }

            GraphCommunity target = existing[matched];
            HashSet<Guid> oldMembers = existingMembers[matched];
            if (members.SetEquals(oldMembers))
            {
                unchanged++;
                continue;
            }

            foreach (Guid gone in oldMembers.Where(id => !members.Contains(id)).OrderBy(id => id))
            {
                target.RemoveMember(gone, now);
            }

            foreach (Guid added in members.Where(id => !oldMembers.Contains(id)).OrderBy(id => id))
            {
                target.AddMember(added, now);
            }

            repository.UpdateCommunity(target);
            updated++;

            if (Churn(oldMembers, members) > _options.ReportChurnThreshold)
            {
                reportTargets.Add(target.Id);
            }
        }

        for (int j = 0; j < existing.Count; j++)
        {
            if (existingToCluster[j] < 0)
            {
                repository.RemoveCommunity(existing[j]);
                removed++;
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new GraphCommunityReconciliationResult(
            reportTargets,
            created,
            updated,
            removed,
            unchanged);
    }

    // تطبیقِ حریصانهٔ یک‌به‌یک بر اساسِ Jaccard نزولی (تساوی‌شکنیِ قطعی با اندیس‌ها).
    private (int[] ClusterToExisting, int[] ExistingToCluster) Match(
        List<HashSet<Guid>> clusters,
        List<HashSet<Guid>> existing)
    {
        int[] clusterToExisting = new int[clusters.Count];
        int[] existingToCluster = new int[existing.Count];
        Array.Fill(clusterToExisting, -1);
        Array.Fill(existingToCluster, -1);

        var pairs = new List<(int Cluster, int Existing, double Jaccard)>();
        for (int i = 0; i < clusters.Count; i++)
        {
            for (int j = 0; j < existing.Count; j++)
            {
                double jaccard = Jaccard(clusters[i], existing[j]);
                if (jaccard >= _options.MatchThreshold)
                {
                    pairs.Add((i, j, jaccard));
                }
            }
        }

        foreach ((int cluster, int existingIndex, _) in pairs
            .OrderByDescending(pair => pair.Jaccard)
            .ThenBy(pair => pair.Cluster)
            .ThenBy(pair => pair.Existing))
        {
            if (clusterToExisting[cluster] < 0 && existingToCluster[existingIndex] < 0)
            {
                clusterToExisting[cluster] = existingIndex;
                existingToCluster[existingIndex] = cluster;
            }
        }

        return (clusterToExisting, existingToCluster);
    }

    private static double Jaccard(HashSet<Guid> left, HashSet<Guid> right)
    {
        if (left.Count == 0 && right.Count == 0)
        {
            return 0;
        }

        int intersection = left.Count(right.Contains);
        int union = left.Count + right.Count - intersection;
        return union == 0 ? 0 : (double)intersection / union;
    }

    private static double Churn(HashSet<Guid> oldMembers, HashSet<Guid> newMembers) =>
        1.0 - Jaccard(oldMembers, newMembers);
}
