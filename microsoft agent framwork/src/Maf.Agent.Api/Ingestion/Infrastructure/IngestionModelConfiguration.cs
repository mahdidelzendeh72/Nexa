using Maf.Agent.Api.Ingestion.Domain;
using Microsoft.EntityFrameworkCore;

namespace Maf.Agent.Api.Ingestion.Infrastructure;

public static class IngestionModelConfiguration
{
    public static ModelBuilder ConfigureIngestionModel(this ModelBuilder builder)
    {
        builder.Entity<IngestionStageRun>(entity =>
        {
            entity.ToTable("IngestionStageRuns");
            entity.HasKey(run => run.Id);
            entity.Property(run => run.StageName)
                .HasMaxLength(IngestionStageRun.MaxStageNameLength);
            entity.Property(run => run.Operation)
                .HasConversion<string>()
                .HasMaxLength(32);
            entity.Property(run => run.Status)
                .HasConversion<string>()
                .HasMaxLength(32);
            entity.Property(run => run.Error)
                .HasMaxLength(IngestionStageRun.MaxErrorLength);
            entity.HasIndex(run => run.DocumentId);
            entity.HasIndex(run => new { run.DocumentId, run.StartedAt });
        });

        return builder;
    }
}
