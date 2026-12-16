using Maf.Agent.Api.GraphRag.Application;
using Maf.Agent.Api.GraphRag.Endpoints;
using Maf.Agent.Api.Knowledge.Application;

namespace Maf.Agent.Api.GraphRag;

public static class GraphRagFeature
{
    public static IServiceCollection AddGraphRagFeature(this IServiceCollection services)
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

        return services;
    }

    public static IEndpointRouteBuilder MapGraphRagFeature(
        this IEndpointRouteBuilder endpoints) =>
        endpoints.MapGraphRagEndpoints();
}
