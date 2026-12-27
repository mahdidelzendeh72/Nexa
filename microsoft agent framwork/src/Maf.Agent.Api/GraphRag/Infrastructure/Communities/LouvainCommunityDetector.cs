using Maf.Agent.Api.GraphRag.Application;

namespace Maf.Agent.Api.GraphRag.Infrastructure.Communities;

/// <summary>
/// تشخیصِ جامعه با روشِ Louvain (بهینه‌سازیِ modularity): فازِ «جابه‌جاییِ محلی» هر گره را
/// به همسایه‌ترین جامعه‌ای می‌برد که بیشترین بهبودِ modularity را بدهد، سپس فازِ «تجمیع»
/// هر جامعه را به یک اَبَرگره تبدیل می‌کند و این دو تا جایی که بهبودی نباشد تکرار می‌شوند.
/// افرازِ نهایی تخت است. قطعی است: گره‌ها بر اساسِ Guid مرتب و index می‌شوند و ترتیبِ
/// پردازش/تساوی‌شکنی ثابت است، پس ورودیِ یکسان همیشه افرازِ یکسان می‌دهد. برخلافِ Leiden
/// تضمینِ «جامعهٔ متصل» ندارد.
/// </summary>
public sealed class LouvainCommunityDetector : ICommunityDetector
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

        int[] originalToCurrent = new int[nodeIds.Length];
        int[] originalToCommunity = new int[nodeIds.Length];
        for (int i = 0; i < nodeIds.Length; i++)
        {
            originalToCurrent[i] = i;
        }

        while (true)
        {
            int[] community = Modularity.LocalMove(
                level,
                Modularity.Singletons(level.NodeCount),
                out bool improved);
            int[] renumbered = Modularity.Renumber(community, out int communityCount);

            for (int original = 0; original < originalToCommunity.Length; original++)
            {
                originalToCommunity[original] = renumbered[originalToCurrent[original]];
            }

            if (!improved || communityCount == level.NodeCount)
            {
                break;
            }

            level = level.Aggregate(renumbered, communityCount);
            Array.Copy(originalToCommunity, originalToCurrent, originalToCurrent.Length);

            if (level.NodeCount <= 1)
            {
                break;
            }
        }

        return Modularity.Group(nodeIds, originalToCommunity);
    }
}
