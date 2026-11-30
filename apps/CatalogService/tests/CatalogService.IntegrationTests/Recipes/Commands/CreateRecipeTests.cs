using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Recipes;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Products.ProductResponses;
using static CatalogService.IntegrationTests.Recipes.RecipeResponses;

namespace CatalogService.IntegrationTests.Recipes.Commands;

public sealed class CreateRecipeTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Theory]
    [InlineData("Administrator")]
    [InlineData("Chef")]
    public async Task Either_write_role_can_save_identical_recipes_for_one_dish(string role)
    {
        var dishId = await SeedDishForRecipeAsync(factory);
        factory.AuthService.Role = role;
        var request = new CreateRecipeRequest("  Рис на пару  ", "  Промыть.\nГотовить на пару.  ", dishId);

        using var first = await _client.PostAsJsonAsync(RecipesUrl, request, Cancellation);
        using var second = await _client.PostAsJsonAsync(RecipesUrl, request, Cancellation);

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        second.StatusCode.Should().Be(HttpStatusCode.Created);
        first.Headers.Location.Should().NotBe(second.Headers.Location);
        var recipe = await ReadAsync<RecipeDto>(first);
        first.Headers.Location.Should().Be(new Uri($"{RecipesUrl}/{recipe.Id}", UriKind.Relative));
        recipe.Name.Should().Be("Рис на пару");
        recipe.PreparationText.Should().Be("Промыть.\nГотовить на пару.");
        recipe.DishId.Should().Be(dishId);
        recipe.ModifiedAt.Should().Be(factory.Clock.UtcNow.UtcDateTime);
    }

    [Theory]
    [InlineData("  ", "Сварить.", "catalog.name.invalid")]
    [InlineData("Рис\nна пару", "Сварить.", "catalog.name.invalid")]
    [InlineData("Рис", "  ", "recipe.preparation_text.invalid")]
    [InlineData("Рис", "Текст\0.", "recipe.preparation_text.invalid")]
    public async Task Create_rejects_invalid_fields(string name, string text, string error)
    {
        var dishId = await SeedDishForRecipeAsync(factory);
        factory.AuthService.Role = "Chef";

        using var create = await _client.PostAsJsonAsync(RecipesUrl, new CreateRecipeRequest(name, text, dishId), Cancellation);

        await AssertErrorAsync(create, HttpStatusCode.BadRequest, error);
        using var list = await _client.GetAsync(RecipesUrl, Cancellation);
        (await ReadAsync<RecipeListItemDto[]>(list)).Should().BeEmpty();
    }

    [Fact]
    public async Task Creation_requires_an_existing_dish()
    {
        factory.AuthService.Role = "Chef";
        using var missing = await _client.PostAsJsonAsync(RecipesUrl,
            new SaveRecipeRequest("Рис", "Сварить."), Cancellation);
        using var unavailable = await _client.PostAsJsonAsync(RecipesUrl,
            new CreateRecipeRequest("Рис", "Сварить.", Guid.NewGuid()), Cancellation);

        await AssertErrorAsync(missing, HttpStatusCode.BadRequest, "dish.id.required");
        await AssertErrorAsync(unavailable, HttpStatusCode.BadRequest, "recipe.dish_unavailable");
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
