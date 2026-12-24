using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Ingestion.Infrastructure;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Maf.Agent.Api.Ingestion;

/// <summary>
/// اسکلتِ مشترکِ pipelineِ واحدِ ingestion را ثبت می‌کند. مرحله‌ها (stageها)،
/// منابعِ backlog و observerهای شکست توسطِ فیچرهای Knowledge و GraphRag ثبت می‌شوند.
/// </summary>
public static class IngestionFeature
{
    public static IServiceCollection AddIngestionFeature(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IIngestionQueue, IngestionQueue>();
        services.AddSingleton<IIngestionProgressRecorder, IngestionProgressRecorder>();
        services.AddScoped<StagePipelineRunner>();
        services.AddScoped<IIngestionPipeline, IngestionPipeline>();
        services.AddScoped<IDocumentDeletionPipeline, DocumentDeletionPipeline>();
        services.AddHostedService<DocumentIngestionWorker>();
        return services;
    }
}
