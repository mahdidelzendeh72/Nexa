namespace Maf.Agent.Api.GraphRag.Infrastructure.Communities;

/// <summary>
/// کمک‌کننده‌های مشترکِ بهینه‌سازیِ modularity: فازِ «جابه‌جاییِ محلیِ» سراسری، محاسبهٔ gain،
/// شماره‌گذاریِ دوبارهٔ قطعی و گروه‌بندیِ خروجی. همه قطعی‌اند (ترتیبِ پردازش و شکستنِ تساوی
/// ثابت) تا آشکارسازها idempotent بمانند.
/// </summary>
internal static class Modularity
{
    public const double Epsilon = 1e-12;
    private const int MaxLocalPasses = 100;

    /// <summary>افرازِ تک‌عضوی (هر گره جامعهٔ خودش).</summary>
    public static int[] Singletons(int nodeCount)
    {
        int[] community = new int[nodeCount];
        for (int i = 0; i < nodeCount; i++)
        {
            community[i] = i;
        }

        return community;
    }

    /// <summary>
    /// هر گره را به همسایه‌ترین جامعه‌ای می‌برد که بیشترین بهبودِ modularity را بدهد و تا
    /// پایدارشدن تکرار می‌کند. از <paramref name="initialCommunity"/> شروع می‌کند (برای
    /// Louvain افرازِ singleton، برای سطوحِ تجمیع‌شدهٔ Leiden افرازِ حمل‌شده). در تساوی،
    /// جامعهٔ با شناسهٔ کوچک‌تر (قطعی).
    /// </summary>
    public static int[] LocalMove(
        ModularityGraph graph,
        int[] initialCommunity,
        out bool improved)
    {
        int n = graph.NodeCount;
        int[] community = (int[])initialCommunity.Clone();
        double[] communityTotal = new double[n];
        for (int i = 0; i < n; i++)
        {
            communityTotal[community[i]] += graph.Degree[i];
        }

        improved = false;
        var neighborWeight = new Dictionary<int, double>();

        for (int pass = 0; pass < MaxLocalPasses; pass++)
        {
            bool movedThisPass = false;

            for (int node = 0; node < n; node++)
            {
                int currentCommunity = community[node];

                neighborWeight.Clear();
                foreach ((int neighbor, double weight) in graph.Adjacency[node])
                {
                    int neighborCommunity = community[neighbor];
                    neighborWeight.TryGetValue(neighborCommunity, out double existing);
                    neighborWeight[neighborCommunity] = existing + weight;
                }

                communityTotal[currentCommunity] -= graph.Degree[node];

                int bestCommunity = currentCommunity;
                double bestGain = Gain(
                    neighborWeight.GetValueOrDefault(currentCommunity),
                    communityTotal[currentCommunity],
                    graph.Degree[node],
                    graph.TwoM);

                foreach (int candidate in neighborWeight.Keys.OrderBy(key => key))
                {
                    double gain = Gain(
                        neighborWeight[candidate],
                        communityTotal[candidate],
                        graph.Degree[node],
                        graph.TwoM);

                    if (gain > bestGain + Epsilon ||
                        (gain > bestGain - Epsilon && candidate < bestCommunity))
                    {
                        bestGain = gain;
                        bestCommunity = candidate;
                    }
                }

                communityTotal[bestCommunity] += graph.Degree[node];
                community[node] = bestCommunity;

                if (bestCommunity != currentCommunity)
                {
                    movedThisPass = true;
                    improved = true;
                }
            }

            if (!movedThisPass)
            {
                break;
            }
        }

        return community;
    }

    /// <summary>سهمِ وزنیِ عضویت منهای جریمهٔ درجه؛ برای مقایسهٔ کاندیداها کافی است.</summary>
    public static double Gain(
        double weightToCommunity,
        double communityTotalWithoutNode,
        double nodeDegree,
        double twoM) =>
        weightToCommunity - (communityTotalWithoutNode * nodeDegree / twoM);

    /// <summary>برچسب‌های پراکنده را به شماره‌های پیوستهٔ ۰..k تبدیل می‌کند (به‌ترتیبِ
    /// کوچک‌ترین عضو، برای قطعی‌بودن).</summary>
    public static int[] Renumber(int[] community, out int communityCount)
    {
        int[] mapping = new int[community.Length];
        Array.Fill(mapping, -1);
        int next = 0;

        for (int node = 0; node < community.Length; node++)
        {
            int label = community[node];
            if (mapping[label] == -1)
            {
                mapping[label] = next++;
            }
        }

        int[] result = new int[community.Length];
        for (int node = 0; node < community.Length; node++)
        {
            result[node] = mapping[community[node]];
        }

        communityCount = next;
        return result;
    }

    /// <summary>گره‌های اصلی را بر اساسِ برچسبِ جامعه گروه‌بندی می‌کند (ترتیبِ ظهور حفظ
    /// می‌شود؛ اعضا به‌ترتیبِ ورودیِ مرتب‌شده می‌مانند).</summary>
    public static IReadOnlyList<IReadOnlyList<Guid>> Group(Guid[] nodeIds, int[] community)
    {
        var buckets = new Dictionary<int, List<Guid>>();
        var order = new List<int>();
        for (int i = 0; i < nodeIds.Length; i++)
        {
            int label = community[i];
            if (!buckets.TryGetValue(label, out List<Guid>? members))
            {
                members = [];
                buckets[label] = members;
                order.Add(label);
            }

            members.Add(nodeIds[i]);
        }

        return [.. order.Select(label => (IReadOnlyList<Guid>)buckets[label])];
    }

    public static IReadOnlyList<IReadOnlyList<Guid>> Singletons(Guid[] nodeIds) =>
        [.. nodeIds.Select(id => (IReadOnlyList<Guid>)new[] { id })];
}
