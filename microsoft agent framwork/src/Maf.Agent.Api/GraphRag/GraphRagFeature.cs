using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Endpoints;
using Maf.Agent.Api.GraphRag.Infrastructure;
using Maf.Agent.Api.GraphRag.Infrastructure.Communities;
using Maf.Agent.Api.GraphRag.Infrastructure.Stages;
using Maf.Agent.Api.Ingestion.Application;
using Maf.Agent.Api.Knowledge.Application;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Neo4j.Driver;

namespace Maf.Agent.Api.GraphRag;

public static class GraphRagFeature
{
    public static IServiceCollection AddGraphRagFeature(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddAuthorizationBuilder()
            .AddPolicy(
                GraphRagPolicies.Read,
                policy => policy.RequireRole(
                    KnowledgeRoles.Reader,
                    KnowledgeRoles.Manager))
            .AddPolicy(
                GraphRagPolicies.Manage,
                policy => policy.RequireRole(KnowledgeRoles.Manager));

        services
            .AddOptions<GraphRagNeo4jOptions>()
            .Bind(configuration.GetSection(GraphRagNeo4jOptions.SectionName))
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Uri),
                "GraphRag:Neo4j:Uri is required.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Username),
                "GraphRag:Neo4j:Username is required.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Password),
                "GraphRag:Neo4j:Password is required.")
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Database),
                "GraphRag:Neo4j:Database is required.")
            .ValidateOnStart();

        services.AddSingleton<IDriver>(provider =>
        {
            GraphRagNeo4jOptions options = provider
                .GetRequiredService<IOptions<GraphRagNeo4jOptions>>()
                .Value;
            return GraphDatabase.Driver(
                options.Uri,
                AuthTokens.Basic(options.Username, options.Password));
        });

        services
            .AddOptions<GraphSyncOptions>()
            .Bind(configuration.GetSection(GraphSyncOptions.SectionName))
            .Validate(
                sync => sync.PollInterval > TimeSpan.Zero,
                "GraphRag:Sync:PollInterval must be positive.")
            .Validate(
                sync => sync.BatchSize > 0,
                "GraphRag:Sync:BatchSize must be positive.")
            .Validate(
                sync => sync.MaxAttempts > 0,
                "GraphRag:Sync:MaxAttempts must be positive.")
            .ValidateOnStart();

        services
            .AddOptions<GraphRagExtractionOptions>()
            .Bind(configuration.GetSection(GraphRagExtractionOptions.SectionName))
            .Validate(
                extraction => extraction.MaxGleanings >= 0,
                "GraphRag:Extraction:MaxGleanings cannot be negative.")
            .Validate(
                extraction => !string.IsNullOrWhiteSpace(extraction.Endpoint),
                "GraphRag:Extraction:Endpoint is required.")
            .Validate(
                extraction => !string.IsNullOrWhiteSpace(extraction.Model),
                "GraphRag:Extraction:Model is required.")
            .Validate(
                extraction => !RequiresApiKey(extraction.Provider) ||
                    !string.IsNullOrWhiteSpace(extraction.ApiKey),
                "GraphRag:Extraction:ApiKey is required when Provider is an OpenAI provider.")
            .ValidateOnStart();

        services
            .AddOptions<GraphDedupOptions>()
            .Bind(configuration.GetSection(GraphDedupOptions.SectionName))
            .Validate(
                dedup => dedup.SimilarityThreshold is >= 0 and <= 1,
                "GraphRag:Dedup:SimilarityThreshold must be between 0 and 1.")
            .Validate(
                dedup => dedup.MaxCandidatesPerNode > 0,
                "GraphRag:Dedup:MaxCandidatesPerNode must be positive.")
            .ValidateOnStart();

        services
            .AddOptions<GraphCommunityOptions>()
            .Bind(configuration.GetSection(GraphCommunityOptions.SectionName))
            .Validate(
                community => community.MatchThreshold is >= 0 and <= 1,
                "GraphRag:Community:MatchThreshold must be between 0 and 1.")
            .Validate(
                community => community.ReportChurnThreshold is >= 0 and <= 1,
                "GraphRag:Community:ReportChurnThreshold must be between 0 and 1.")
            .Validate(
                community => community.MinCommunitySize >= 1,
                "GraphRag:Community:MinCommunitySize must be at least 1.")
            .ValidateOnStart();

        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<IGraphWriteRepository, GraphWriteRepository>();
        services.AddScoped<IGraphUnitOfWork, GraphUnitOfWork>();
        services.AddScoped<IGraphDocumentCleaner, GraphDocumentCleanupService>();
        services.AddScoped<IGraphNodeMerger, GraphNodeMerger>();
        services.AddScoped<IGraphDuplicateCandidateSource, TrigramGraphDuplicateCandidateSource>();

        // استخراجگرِ گراف: clientِ اختصاصی singleton، خودِ استخراجگر scoped.
        services.AddSingleton<GraphRagChatClientProvider>();
        services.AddScoped<IGraphEntityExtractor>(provider => new StructuredGraphEntityExtractor(
            provider.GetRequiredService<GraphRagChatClientProvider>().Client,
            provider.GetRequiredService<IOptions<GraphRagExtractionOptions>>(),
            provider.GetRequiredService<ILogger<StructuredGraphEntityExtractor>>()));
        services.AddScoped<IGraphExtractionPersister, GraphExtractionPersister>();
        services.AddScoped<IGraphSearchService, GraphSearchService>();
        services.AddSingleton<GraphSearchChatTools>();
        services.AddScoped<IGraphDuplicateAdjudicator>(provider => new LlmGraphDuplicateAdjudicator(
            provider.GetRequiredService<GraphRagChatClientProvider>().Client,
            provider.GetRequiredService<ILogger<LlmGraphDuplicateAdjudicator>>()));

        // تشخیصِ جامعه: الگوریتم بر اساسِ options انتخاب می‌شود (پیش‌فرض Leiden).
        services.AddSingleton<LeidenCommunityDetector>();
        services.AddSingleton<LouvainCommunityDetector>();
        services.AddSingleton<ICommunityDetector>(provider =>
            provider.GetRequiredService<IOptions<GraphCommunityOptions>>().Value.Algorithm
                    == CommunityAlgorithm.Louvain
                ? provider.GetRequiredService<LouvainCommunityDetector>()
                : provider.GetRequiredService<LeidenCommunityDetector>());
        services.AddScoped<IGraphCommunityReconciler, GraphCommunityReconciler>();
        services.AddScoped<IGraphCommunityReportGenerator>(provider =>
            new LlmGraphCommunityReportGenerator(
                provider.GetRequiredService<GraphRagChatClientProvider>().Client,
                provider.GetRequiredService<TimeProvider>(),
                provider.GetRequiredService<IOptions<GraphCommunityOptions>>(),
                provider.GetRequiredService<ILogger<LlmGraphCommunityReportGenerator>>()));
        services.AddScoped<IGraphCommunityReportService, GraphCommunityReportService>();

        // مرحلهٔ گراف در pipelineِ واحدِ ingestion (بعد از مرحله‌های Knowledge).
        services.AddScoped<IIngestionStage, GraphIngestionStage>();
        // مرحلهٔ dedup بعد از استخراجِ گراف.
        services.AddScoped<IIngestionStage, GraphDedupStage>();
        // مرحلهٔ تشخیصِ جامعه بعد از dedup.
        services.AddScoped<IIngestionStage, GraphCommunityStage>();
        services.AddScoped<IIngestionBacklogSource, GraphBacklogSource>();

        // مرحلهٔ گراف در pipelineِ حذف (اول اجرا می‌شود).
        services.AddScoped<IDocumentDeletionStage, GraphDocumentDeletionStage>();

        services.AddScoped<IGraphProjectionWriter, Neo4jGraphProjectionWriter>();
        services.AddHostedService<Neo4jGraphSchemaInitializer>();
        services.AddHostedService<GraphSyncWorker>();

        return services;
    }

    public static IEndpointRouteBuilder MapGraphRagFeature(
        this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGraphRagEndpoints();

    private static bool RequiresApiKey(string provider) =>
        provider.Trim().ToLowerInvariant() is "openai" or "openaicompatible";
}
