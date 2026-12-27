using Maf.Agent.Api.GraphRag.Application;

namespace Maf.Agent.Api.GraphRag.Infrastructure.Communities;

/// <summary>
/// تشخیصِ جامعه با روشِ Leiden (Traag/Waltman/van Eck, 2019): مثلِ Louvain از «جابه‌جاییِ
/// محلی» و «تجمیع» استفاده می‌کند ولی بینشان یک فازِ «refinement» می‌گذارد. در refinement هر
/// جامعهٔ حاصل از جابه‌جاییِ محلی از افرازِ singleton و تنها با جابه‌جاییِ درون‌جامعه‌ای و
/// روی یال‌ها دوباره به زیرجامعه‌های <b>متصل</b> شکسته می‌شود؛ گرافِ تجمیع‌شده بر پایهٔ همین
/// زیرجامعه‌ها ساخته می‌شود (نه خودِ جامعه‌ها) و افرازِ اولیه‌اش از جامعهٔ تصفیه‌نشده حمل
/// می‌شود. چون زیرجامعه‌ها در گرافِ تجمیع‌شده گرهِ جداگانه می‌مانند، جابه‌جاییِ محلیِ بعدی
/// می‌تواند تکه‌های ناپیوسته را جدا کند؛ نتیجه <b>تضمینِ جامعه‌های متصل</b> است — چیزی که
/// Louvain ندارد.
/// <para>
/// دو انحراف از مقالهٔ اصلی برای idempotency: (۱) انتخابِ جامعه در refinement به‌جای
/// تصادفیِ متناسب با exp(gain/θ)، قطعی و بیشینه‌gain است (حدِ θ→۰)؛ (۲) شرطِ
/// «well-connected» به «connected» تضعیف شده که برای تضمینِ اتصال کافی است. پس ورودیِ
/// یکسان همیشه افرازِ یکسان می‌دهد.
/// </para>
/// </summary>
public sealed class LeidenCommunityDetector : ICommunityDetector
{
    public IReadOnlyList<IReadOnlyList<Guid>> Detect(CommunityDetectionGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);

        Guid[] nodeIds = [.. graph.Nodes.Distinct().OrderBy(id => id)];
        if (nodeIds.Length == 0)
        {
            return [];
        }

        var indexOf = new Dictionary<Guid, int>(nodeIds.Length);
        for (int i = 0; i < nodeIds.Length; i++)
        {
            indexOf[nodeIds[i]] = i;
        }

        ModularityGraph level = ModularityGraph.FromEdges(nodeIds.Length, graph.Edges, indexOf);
        if (level.TwoM <= Modularity.Epsilon)
        {
            return Modularity.Singletons(nodeIds);
        }

        // نگاشتِ هر گرهِ اصلی به گرهِ سطحِ جاری و جامعهٔ نهایی‌اش.
        int[] originalToNode = Modularity.Singletons(nodeIds.Length);
        int[] originalToCommunity = new int[nodeIds.Length];

        int[] partition = Modularity.Singletons(level.NodeCount);

        while (true)
        {
            partition = Modularity.LocalMove(level, partition, out bool improved);
            int[] community = Modularity.Renumber(partition, out int communityCount);

            for (int original = 0; original < originalToCommunity.Length; original++)
            {
                originalToCommunity[original] = community[originalToNode[original]];
            }

            if (!improved || communityCount == level.NodeCount)
            {
                break;
            }

            // refinement: هر جامعه را به زیرجامعه‌های متصل بشکن.
            int[] refined = Refine(level, community);
            int[] refinedContiguous = Modularity.Renumber(refined, out int refinedCount);

            // افرازِ اولیهٔ گرافِ تجمیع‌شده از جامعهٔ تصفیه‌نشده حمل می‌شود: هر زیرجامعه به
            // همان جامعه‌ای می‌رود که عضوهایش در community داشتند.
            int[] aggregateInitial = new int[refinedCount];
            Array.Fill(aggregateInitial, -1);
            for (int node = 0; node < level.NodeCount; node++)
            {
                int bucket = refinedContiguous[node];
                if (aggregateInitial[bucket] == -1)
                {
                    aggregateInitial[bucket] = community[node];
                }
            }

            level = level.Aggregate(refinedContiguous, refinedCount);
            for (int original = 0; original < originalToNode.Length; original++)
            {
                originalToNode[original] = refinedContiguous[originalToNode[original]];
            }

            partition = aggregateInitial;
        }

        return Modularity.Group(nodeIds, originalToCommunity);
    }

    /// <summary>
    /// درونِ هر جامعهٔ <paramref name="community"/>، از افرازِ singleton شروع و تنها با
    /// جابه‌جاییِ محلیِ محدود به همان جامعه (و فقط روی یال‌ها) زیرجامعه‌های متصل می‌سازد.
    /// چون گره تنها به جامعه‌ای می‌پیوندد که به آن یال دارد، هر زیرجامعهٔ حاصل متصل است.
    /// </summary>
    private static int[] Refine(ModularityGraph graph, int[] community)
    {
        int n = graph.NodeCount;
        int[] refined = Modularity.Singletons(n);
        double[] refinedTotal = new double[n];
        for (int i = 0; i < n; i++)
        {
            refinedTotal[i] = graph.Degree[i];
        }

        // گره‌ها را بر اساسِ جامعهٔ تصفیه‌نشده گروه‌بندی کن (پردازشِ قطعی به‌ترتیبِ شماره).
        var membersByCommunity = new Dictionary<int, List<int>>();
        for (int node = 0; node < n; node++)
        {
            if (!membersByCommunity.TryGetValue(community[node], out List<int>? members))
            {
                members = [];
                membersByCommunity[community[node]] = members;
            }

            members.Add(node);
        }

        var neighborWeight = new Dictionary<int, double>();
        foreach (int communityLabel in membersByCommunity.Keys.OrderBy(key => key))
        {
            List<int> members = membersByCommunity[communityLabel];

            for (int pass = 0; pass < members.Count + 1; pass++)
            {
                bool moved = false;

                foreach (int node in members)
                {
                    int currentRefined = refined[node];

                    neighborWeight.Clear();
                    foreach ((int neighbor, double weight) in graph.Adjacency[node])
                    {
                        // فقط همسایه‌های داخلِ همین جامعه (جابه‌جایی محدود به جامعه است).
                        if (community[neighbor] != communityLabel)
                        {
                            continue;
                        }

                        neighborWeight.TryGetValue(refined[neighbor], out double existing);
                        neighborWeight[refined[neighbor]] = existing + weight;
                    }

                    refinedTotal[currentRefined] -= graph.Degree[node];

                    int bestRefined = currentRefined;
                    double bestGain = Modularity.Gain(
                        neighborWeight.GetValueOrDefault(currentRefined),
                        refinedTotal[currentRefined],
                        graph.Degree[node],
                        graph.TwoM);

                    // فقط زیرجامعه‌هایی که گره به آن‌ها یال دارد کاندیدند ⇒ اتصال حفظ می‌شود.
                    foreach (int candidate in neighborWeight.Keys.OrderBy(key => key))
                    {
                        double gain = Modularity.Gain(
                            neighborWeight[candidate],
                            refinedTotal[candidate],
                            graph.Degree[node],
                            graph.TwoM);

                        if (gain > bestGain + Modularity.Epsilon ||
                            (gain > bestGain - Modularity.Epsilon && candidate < bestRefined))
                        {
                            bestGain = gain;
                            bestRefined = candidate;
                        }
                    }

                    refinedTotal[bestRefined] += graph.Degree[node];
                    refined[node] = bestRefined;

                    if (bestRefined != currentRefined)
                    {
                        moved = true;
                    }
                }

                if (!moved)
                {
                    break;
                }
            }
        }

        return refined;
    }
}
