using CatalogService.Contracts.Recipes;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Products.ProductResponses;
using static CatalogService.IntegrationTests.Recipes.RecipeResponses;

namespace CatalogService.IntegrationTests.Recipes.Queries;

public sealed class ListRecipesTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Fact]
    public async Task List_searches_recipe_names_literally_and_sorts_without_regard_to_case()
    {
        var dishId = await SeedDishForRecipeAsync(factory);
        var soup = await SeedRecipeAsync(factory, dishId, "Суп");
        var rice = await SeedRecipeAsync(factory, dishId, "рис 50%_!");
        var barley = await SeedRecipeAsync(factory, dishId, "Перловка");
        await SeedRecipeAsync(factory, dishId, "Рис 50xyz");

        using var list = await _client.GetAsync(RecipesUrl, Cancellation);
        using var search = await _client.GetAsync($"{RecipesUrl}?search={Uri.EscapeDataString("  РИС 50%_!  ")}", Cancellation);

        var all = await ReadAsync<RecipeListItemDto[]>(list);
        all.Select(recipe => recipe.Name).Should().Equal("Перловка", "рис 50%_!", "Рис 50xyz", "Суп");
        all.Where(recipe => recipe.Id == soup.Id || recipe.Id == barley.Id).Should().OnlyContain(
            recipe => recipe.DishId == dishId && recipe.DishName == "Рисовая каша");

        var match = (await ReadAsync<RecipeListItemDto[]>(search)).Should().ContainSingle().Subject;
        match.Id.Should().Be(rice.Id);
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
