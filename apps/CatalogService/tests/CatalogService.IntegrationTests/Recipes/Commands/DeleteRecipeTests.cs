using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Recipes;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Products.ProductResponses;
using static CatalogService.IntegrationTests.Recipes.RecipeResponses;

namespace CatalogService.IntegrationTests.Recipes.Commands;

public sealed class DeleteRecipeTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Theory]
    [InlineData("Administrator")]
    [InlineData("Chef")]
    public async Task Either_write_role_can_delete_a_recipe(string role)
    {
        var dishId = await SeedDishForRecipeAsync(factory);
        var recipe = await SeedRecipeAsync(factory, dishId);
        var recipeUrl = $"{RecipesUrl}/{recipe.Id}";
        var form = new SaveRecipeRequest("Рис", "Томить.");

        factory.AuthService.Role = role;
        using var deleted = await _client.DeleteAsync(recipeUrl, Cancellation);
        deleted.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadAsync<DeleteRecipeResponse>(deleted)).Should().Be(new DeleteRecipeResponse(recipe.Id, true));

        using var unavailable = await _client.GetAsync(recipeUrl, Cancellation);
        using var repeated = await _client.DeleteAsync(recipeUrl, Cancellation);
        using var editDeleted = await _client.PutAsJsonAsync(recipeUrl, form, Cancellation);
        foreach (var response in new[] { unavailable, repeated, editDeleted })
        {
            await AssertErrorAsync(response, HttpStatusCode.NotFound, "recipe.not_found");
        }

        using var list = await _client.GetAsync(RecipesUrl, Cancellation);
        (await ReadAsync<RecipeListItemDto[]>(list)).Should().BeEmpty();
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
