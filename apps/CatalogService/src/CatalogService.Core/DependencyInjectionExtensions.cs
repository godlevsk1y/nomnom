using CatalogService.Core.Features.Recipes;
using Dapper;
using Godleback.Shared.Core.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace CatalogService.Core;

public static class DependencyInjectionExtensions
{
    public static IServiceCollection AddCore(this IServiceCollection services, IConfiguration configuration)
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;
        services.AddHandlersAndValidators(typeof(DependencyInjectionExtensions).Assembly);
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<RecipeCleanup>();
        return services;
    }
}
