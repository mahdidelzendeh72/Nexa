using Maf.Agent.Api.GraphRag.Application;

namespace Maf.Agent.Api.GraphRag.Infrastructure.Communities;

/// <summary>
/// گرافِ کاریِ وزن‌دار و بدونِ‌جهت بر پایهٔ index، مشترک بینِ آشکارسازهای مبتنی بر
/// modularity (Louvain و Leiden). self-loopها جدا نگه داشته می‌شوند (وزنِ درونیِ
/// اَبَرگره) و در درجه دوبار شمرده می‌شوند. <c>TwoM</c> برابرِ مجموعِ درجه‌ها (۲m) است و
/// در تجمیع ثابت می‌ماند.
/// </summary>
internal sealed class ModularityGraph
{
    private ModularityGraph(
        List<(int Neighbor, double Weight)>[] adjacency,
        double[] selfLoop,
        double[] degree,
        double twoM)
    {
        Adjacency = adjacency;
        SelfLoop = selfLoop;
        Degree = degree;
        TwoM = twoM;
    }

    public int NodeCount => Adjacency.Length;

    public List<(int Neighbor, double Weight)>[] Adjacency { get; }

    public double[] SelfLoop { get; }

    public double[] Degree { get; }

    public double TwoM { get; }

    public static ModularityGraph FromEdges(
        int nodeCount,
        IReadOnlyList<CommunityDetectionEdge> edges,
        IReadOnlyDictionary<Guid, int> indexOf)
    {
        var weights = new Dictionary<(int, int), double>();
        double[] selfLoop = new double[nodeCount];

        foreach (CommunityDetectionEdge edge in edges)
        {
            if (!indexOf.TryGetValue(edge.Source, out int source) ||
                !indexOf.TryGetValue(edge.Target, out int target) ||
                edge.Weight <= 0)
            {
                continue;
            }

            if (source == target)
            {
                selfLoop[source] += edge.Weight;
                continue;
            }

            (int, int) key = source < target ? (source, target) : (target, source);
            weights.TryGetValue(key, out double existing);
            weights[key] = existing + edge.Weight;
        }

        var adjacency = new List<(int, double)>[nodeCount];
        for (int i = 0; i < nodeCount; i++)
        {
            adjacency[i] = [];
        }

        foreach (((int a, int b), double weight) in weights)
        {
            adjacency[a].Add((b, weight));
            adjacency[b].Add((a, weight));
        }

        return Build(adjacency, selfLoop);
    }

    /// <summary>
    /// گرافِ تجمیع‌شده را می‌سازد که در آن هر جامعه (با شماره‌گذاریِ <paramref name="community"/>
    /// از ۰ تا <paramref name="communityCount"/>) یک اَبَرگره می‌شود؛ وزنِ یال‌های درونی به
    /// self-loop و وزنِ یال‌های بینِ جامعه‌ها به یال‌های اَبَرگره تبدیل می‌شوند.
    /// </summary>
    public ModularityGraph Aggregate(int[] community, int communityCount)
    {
        var between = new Dictionary<(int, int), double>();
        double[] internalWeight = new double[communityCount];
        double[] aggregatedSelfLoop = new double[communityCount];

        for (int node = 0; node < NodeCount; node++)
        {
            aggregatedSelfLoop[community[node]] += SelfLoop[node];
            foreach ((int neighbor, double weight) in Adjacency[node])
            {
                int ca = community[node];
                int cb = community[neighbor];
                if (ca == cb)
                {
                    internalWeight[ca] += weight;
                }
                else
                {
                    (int, int) key = ca < cb ? (ca, cb) : (cb, ca);
                    between.TryGetValue(key, out double existing);
                    between[key] = existing + weight;
                }
            }
        }

        var adjacency = new List<(int, double)>[communityCount];
        for (int i = 0; i < communityCount; i++)
        {
            adjacency[i] = [];
            // adjacency دوبار شمرده؛ وزنِ یالِ درونی نصفِ آن است.
            aggregatedSelfLoop[i] += internalWeight[i] / 2.0;
        }

        foreach (((int a, int b), double weight) in between)
        {
            double halved = weight / 2.0;
            adjacency[a].Add((b, halved));
            adjacency[b].Add((a, halved));
        }

        return Build(adjacency, aggregatedSelfLoop);
    }

    private static ModularityGraph Build(
        List<(int Neighbor, double Weight)>[] adjacency,
        double[] selfLoop)
    {
        double[] degree = new double[adjacency.Length];
        double twoM = 0;
        for (int i = 0; i < adjacency.Length; i++)
        {
            double sum = 2.0 * selfLoop[i];
            foreach ((int _, double weight) in adjacency[i])
            {
                sum += weight;
            }

            degree[i] = sum;
            twoM += sum;
        }

        return new ModularityGraph(adjacency, selfLoop, degree, twoM);
    }
}
