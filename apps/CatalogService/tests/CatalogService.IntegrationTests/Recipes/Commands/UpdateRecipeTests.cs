using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Recipes;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Products.ProductResponses;
using static CatalogService.IntegrationTests.Recipes.RecipeResponses;

namespace CatalogService.IntegrationTests.Recipes.Commands;

public sealed class UpdateRecipeTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Theory]
    [InlineData("Administrator")]
    [InlineData("Chef")]
    public async Task Either_write_role_can_edit_a_recipe_without_moving_it(string role)
    {
        var dishId = await SeedDishForRecipeAsync(factory);
        var otherDishId = await SeedDishForRecipeAsync(factory, "Овёс");
        var recipe = await SeedRecipeAsync(factory, dishId);
        var recipeUrl = $"{RecipesUrl}/{recipe.Id}";

        factory.AuthService.Role = role;
        factory.Clock.UtcNow = factory.Clock.UtcNow.AddMinutes(1);
        var form = new { Name = "Рис", PreparationText = "  Томить.  ", DishId = otherDishId };
        using var edited = await _client.PutAsJsonAsync(recipeUrl, form, Cancellation);
        edited.StatusCode.Should().Be(HttpStatusCode.OK);
        using var details = await _client.GetAsync(recipeUrl, Cancellation);
        var saved = await ReadAsync<RecipeDetailsDto>(details);
        saved.Id.Should().Be(recipe.Id);
        saved.DishId.Should().Be(dishId);
        saved.Name.Should().Be("Рис");
        saved.PreparationText.Should().Be("Томить.");
        saved.ModifiedAt.Should().Be(factory.Clock.UtcNow.UtcDateTime);
    }

    [Fact]
    public async Task Update_rejects_invalid_text_and_preserves_the_recipe()
    {
        var dishId = await SeedDishForRecipeAsync(factory);
        var recipe = await SeedRecipeAsync(factory, dishId);
        factory.AuthService.Role = "Chef";
        var url = $"{RecipesUrl}/{recipe.Id}";

        using var update = await _client.PutAsJsonAsync(url, new SaveRecipeRequest("Рис", "  "), Cancellation);

        await AssertErrorAsync(update, HttpStatusCode.BadRequest, "recipe.preparation_text.invalid");
        using var details = await _client.GetAsync(url, Cancellation);
        var saved = await ReadAsync<RecipeDetailsDto>(details);
        saved.Name.Should().Be(recipe.Name);
        saved.PreparationText.Should().Be(recipe.PreparationText);
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
