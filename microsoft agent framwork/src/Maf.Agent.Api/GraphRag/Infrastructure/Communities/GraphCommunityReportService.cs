using Maf.Agent.Api.Data;
using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.GraphRag.Infrastructure.Communities;

/// <summary>
/// برای جامعه‌هایی که reconciliation نشانه کرده گزارش می‌سازد: اعضا و روابطِ درونِ هر
/// جامعه را از Postgres می‌خواند، context را به <see cref="IGraphCommunityReportGenerator"/>
/// می‌دهد و گزارشِ حاصل را روی جامعه ذخیره می‌کند (که از طریقِ Outbox به Neo4j هم سینک
/// می‌شود). جامعه‌هایی که در فهرست نیستند دست‌نخورده می‌مانند (گزارشِ قبلی حفظ می‌شود).
/// </summary>
public sealed class GraphCommunityReportService(
    ApplicationDbContext dbContext,
    IGraphWriteRepository repository,
    IGraphUnitOfWork unitOfWork,
    IGraphCommunityReportGenerator generator,
    TimeProvider timeProvider)
    : IGraphCommunityReportService
{
    public async Task GenerateAsync(
        IReadOnlyList<Guid> communityIds,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(communityIds);
        if (communityIds.Count == 0)
        {
            return;
        }

        DateTimeOffset now = timeProvider.GetUtcNow();
        bool changed = false;

        foreach (Guid communityId in communityIds)
        {
            GraphCommunity? community =
                await repository.FindCommunityAsync(communityId, cancellationToken);
            if (community is null)
            {
                continue;
            }

            Guid[] memberIds = [.. community.MemberNodeIds];

            List<GraphNode> nodes = await dbContext.GraphNodes
                .Where(node => memberIds.Contains(node.Id))
                .ToListAsync(cancellationToken);
            Dictionary<Guid, string> labelById = nodes.ToDictionary(
                node => node.Id,
                node => node.Label);

            List<CommunityReportMember> members =
                [.. nodes.Select(node => new CommunityReportMember(node.Label, node.Type.Value))];

            List<GraphEdge> edges = await dbContext.GraphEdges
                .Where(edge =>
                    memberIds.Contains(edge.SourceNodeId) &&
                    memberIds.Contains(edge.TargetNodeId))
                .ToListAsync(cancellationToken);
            List<CommunityReportRelationship> relationships =
            [
                .. edges
                    .Where(edge =>
                        labelById.ContainsKey(edge.SourceNodeId) &&
                        labelById.ContainsKey(edge.TargetNodeId))
                    .Select(edge => new CommunityReportRelationship(
                        labelById[edge.SourceNodeId],
                        edge.Type.Value,
                        labelById[edge.TargetNodeId])),
            ];

            CommunityReportContext context = new(members, relationships);
            CommunityReport report = await generator.GenerateAsync(context, cancellationToken);

            community.SetReport(report, now);
            repository.UpdateCommunity(community);
            changed = true;
        }

        if (changed)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
