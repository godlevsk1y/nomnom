using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Recipes;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Dishes.DishResponses;
using static CatalogService.IntegrationTests.Products.ProductResponses;
using static CatalogService.IntegrationTests.Recipes.RecipeResponses;

namespace CatalogService.IntegrationTests.Recipes.Queries;

public sealed class GetRecipeDetailsTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Fact]
    public async Task Recipe_details_show_current_dish_composition()
    {
        var dishId = await SeedDishForRecipeAsync(factory);
        var recipe = await SeedRecipeAsync(factory, dishId);
        factory.AuthService.Role = "Manager";
        var barley = await SeedProductAsync(factory, "Перловка");
        var dishForm = DishRequest(barley.Id) with { Name = "Перловая каша", YieldGrams = 200.50m };
        using var edited = await _client.PutAsJsonAsync($"/dishes/{dishId}", dishForm, Cancellation);
        edited.StatusCode.Should().Be(HttpStatusCode.OK);

        using var details = await _client.GetAsync($"{RecipesUrl}/{recipe.Id}", Cancellation);
        details.StatusCode.Should().Be(HttpStatusCode.OK);
        var saved = await ReadAsync<RecipeDetailsDto>(details);
        saved.DishId.Should().Be(dishId);
        saved.DishName.Should().Be("Перловая каша");
        saved.YieldGrams.Should().Be(200.50m);
        saved.PreparationText.Should().Be("Промыть.\nСварить.");
        saved.ModifiedAt.Should().Be(recipe.ModifiedAt);
        var ingredient = saved.Ingredients.Should().ContainSingle().Subject;
        ingredient.ProductId.Should().Be(barley.Id);
        ingredient.ProductName.Should().Be("Перловка");
        ingredient.WeightGrams.Should().Be(30m);
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
