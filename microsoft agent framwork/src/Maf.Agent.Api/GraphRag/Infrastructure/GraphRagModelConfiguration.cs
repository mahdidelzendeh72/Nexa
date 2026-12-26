using Maf.Agent.Api.GraphRag.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Maf.Agent.Api.GraphRag.Infrastructure;

public static class GraphRagModelConfiguration
{
    public static ModelBuilder ConfigureGraphRagModel(this ModelBuilder builder)
    {
        builder.Entity<GraphNode>(entity =>
        {
            entity.ToTable("GraphNodes");
            entity.HasKey(node => node.Id);
            entity.Property(node => node.Label).HasMaxLength(GraphNode.MaxLabelLength);
            entity.Property(node => node.Type)
                .HasConversion(type => type.Value, value => NodeType.From(value))
                .HasMaxLength(NodeType.MaxLength);
            entity.Property(node => node.Confidence)
                .HasConversion<string>()
                .HasMaxLength(32);
            entity.Property(node => node.Version).IsConcurrencyToken();
            entity.PrimitiveCollection(node => node.Aliases)
                .HasColumnType("jsonb")
                .UsePropertyAccessMode(PropertyAccessMode.Field);
            entity.HasIndex(node => node.Type);
            entity.HasIndex(node => node.MergedIntoId);
            // indexِ trigram برای کاندیدیابیِ dedup با شباهتِ pg_trgm روی برچسب.
            entity
                .HasIndex(node => node.Label)
                .HasMethod("GIN")
                .HasOperators("gin_trgm_ops");
        });

        builder.Entity<GraphEdge>(entity =>
        {
            entity.ToTable("GraphEdges");
            entity.HasKey(edge => edge.Id);
            entity.Property(edge => edge.Type)
                .HasConversion(type => type.Value, value => RelationType.From(value))
                .HasMaxLength(RelationType.MaxLength);
            entity.Property(edge => edge.Confidence)
                .HasConversion<string>()
                .HasMaxLength(32);
            entity.Property(edge => edge.Version).IsConcurrencyToken();
            entity.HasIndex(edge => edge.SourceNodeId);
            entity.HasIndex(edge => edge.TargetNodeId);
            entity.HasIndex(edge => edge.Type);
            entity.HasIndex(edge => new { edge.SourceNodeId, edge.TargetNodeId, edge.Type });
        });

        builder.Entity<GraphCommunity>(entity =>
        {
            entity.ToTable("GraphCommunities");
            entity.HasKey(community => community.Id);
            entity.Property(community => community.Version).IsConcurrencyToken();

            entity.PrimitiveCollection(community => community.MemberNodeIds)
                .HasColumnType("jsonb")
                .UsePropertyAccessMode(PropertyAccessMode.Field);

            entity.OwnsOne(community => community.Report, report =>
            {
                report.Property(value => value.Title)
                    .HasColumnName("ReportTitle")
                    .HasMaxLength(CommunityReport.MaxTitleLength);
                report.Property(value => value.Summary).HasColumnName("ReportSummary");
                report.Property(value => value.Model)
                    .HasColumnName("ReportModel")
                    .HasMaxLength(256);
                report.Property(value => value.TokenUsage).HasColumnName("ReportTokenUsage");
                report.Property(value => value.GeneratedAt).HasColumnName("ReportGeneratedAt");
            });
        });

        builder.Entity<GraphSourceLink>(entity =>
        {
            entity.ToTable("GraphSourceLinks");
            entity.HasKey(link => link.Id);
            entity.Property(link => link.EntityKind)
                .HasConversion<string>()
                .HasMaxLength(32);
            entity.Property(link => link.SourceType)
                .HasMaxLength(GraphSourceLink.MaxSourceTypeLength);
            entity.Property(link => link.SourceHash)
                .HasMaxLength(GraphSourceLink.MaxSourceHashLength);
            entity.Property(link => link.Snippet)
                .HasMaxLength(GraphSourceLink.MaxSnippetLength);
            entity.HasIndex(link => new { link.EntityKind, link.EntityId });
            entity.HasIndex(link => link.DocumentId);
            entity.HasIndex(link => link.ChunkId);
            entity.HasIndex(link => new
                {
                    link.EntityKind,
                    link.EntityId,
                    link.DocumentId,
                    link.ChunkId,
                })
                .IsUnique();
        });

        builder.Entity<GraphDocumentIngestion>(entity =>
        {
            entity.ToTable("GraphDocumentIngestions");
            entity.HasKey(ingestion => ingestion.DocumentId);
            entity.Property(ingestion => ingestion.Status)
                .HasConversion<string>()
                .HasMaxLength(32);
            entity.Property(ingestion => ingestion.ContentHash).HasMaxLength(64);
            entity.HasIndex(ingestion => ingestion.Status);
        });

        builder.Entity<GraphSyncOutboxEntry>(entity =>
        {
            entity.ToTable("GraphSyncOutbox");
            entity.HasKey(outbox => outbox.Id);
            entity.Property(outbox => outbox.EntityKind)
                .HasConversion<string>()
                .HasMaxLength(32);
            entity.Property(outbox => outbox.Operation)
                .HasConversion<string>()
                .HasMaxLength(32);
            entity.Property(outbox => outbox.Status)
                .HasConversion<string>()
                .HasMaxLength(32);
            entity.Property(outbox => outbox.Payload).HasColumnType("jsonb");
            entity.HasIndex(outbox => outbox.Status);
            entity.HasIndex(outbox => new { outbox.Status, outbox.Id });
            entity.HasIndex(outbox => new { outbox.EntityKind, outbox.EntityId });
        });

        return builder;
    }
}
