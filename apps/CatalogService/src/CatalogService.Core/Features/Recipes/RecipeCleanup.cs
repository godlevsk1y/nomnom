using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Recipes;

public sealed class RecipeCleanup(IRecipesRepository recipes, TimeProvider clock)
{
    private static readonly TimeSpan Retention = TimeSpan.FromHours(336);

    public Task<UnitResult<Error>> RunAsync(CancellationToken cancellationToken) =>
        recipes.PurgeDeletedAsync((clock.GetUtcNow() - Retention).UtcDateTime, cancellationToken);
}
