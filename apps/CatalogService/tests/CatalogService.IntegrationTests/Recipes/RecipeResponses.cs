using CatalogService.Contracts.Recipes;
using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using CatalogService.Infrastructure.Postgres;
using Microsoft.Extensions.DependencyInjection;
using static CatalogService.IntegrationTests.Dishes.DishResponses;
using static CatalogService.IntegrationTests.Products.ProductResponses;

namespace CatalogService.IntegrationTests.Recipes;

internal static class RecipeResponses
{
    internal const string RecipesUrl = "/recipes";

    internal static async Task<Guid> SeedDishForRecipeAsync(CatalogServiceTestWebFactory factory, string productName = "Рис")
    {
        var product = await SeedProductAsync(factory, productName);
        return (await SeedDishAsync(factory, DishRequest(product.Id))).Id;
    }

    internal static async Task<RecipeDto> SeedRecipeAsync(
        CatalogServiceTestWebFactory factory, Guid dishId, string name = "Рис на пару")
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogServiceDbContext>();
        const string text = "Промыть.\nСварить.";
        var recipe = Recipe.Create(CatalogName.Create(name).Value, PreparationText.Create(text).Value,
            DishId.Create(dishId).Value, factory.Clock.UtcNow.UtcDateTime);
        database.Recipes.Add(recipe);
        await database.SaveChangesAsync(Cancellation);
        return new RecipeDto(recipe.Id.Value, name, text, dishId, recipe.ModifiedAt);
    }
}
