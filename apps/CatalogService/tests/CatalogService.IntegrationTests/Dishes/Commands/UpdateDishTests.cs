using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Dishes;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Dishes.DishResponses;
using static CatalogService.IntegrationTests.Products.ProductResponses;

namespace CatalogService.IntegrationTests.Dishes.Commands;

public sealed class UpdateDishTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Fact]
    public async Task Update_replaces_composition_and_preserves_authorship()
    {
        var first = await SeedProductAsync(factory, "Рис");
        var second = await SeedProductAsync(factory, "Курица");
        factory.AuthService.Role = "Administrator";
        var dish = await SeedDishAsync(factory, DishRequest(first.Id, Guid.NewGuid()));
        factory.Clock.UtcNow = factory.Clock.UtcNow.AddMinutes(1);

        using var updated = await _client.PutAsJsonAsync($"/dishes/{dish.Id}",
            DishRequest(second.Id) with
            {
                Name = "Куриный суп",
                Ingredients = [new(second.Id, 50m)],
                RemovePhoto = true,
            }, Cancellation);
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        var details = await GetDishAsync(_client, dish.Id);
        details.Name.Should().Be("Куриный суп");
        details.PhotoId.Should().BeNull();
        details.AuthorId.Should().Be(dish.AuthorId);
        details.ModifiedAt.Should().Be(factory.Clock.UtcNow.UtcDateTime);
        details.Ingredients.Should().Equal(new IngredientDto(second.Id, "Курица", 50m));
    }

    [Fact]
    public async Task Failed_update_preserves_the_photo_and_complete_ingredient_list()
    {
        var first = await SeedProductAsync(factory, "Рис");
        var second = await SeedProductAsync(factory, "Курица");
        factory.AuthService.Role = "Manager";
        var originalPhoto = Guid.NewGuid();
        var usedPhoto = Guid.NewGuid();
        var dish = await SeedDishAsync(factory, DishRequest(first.Id, originalPhoto));
        await SeedDishAsync(factory, DishRequest(second.Id, usedPhoto));

        using var response = await _client.PutAsJsonAsync($"/dishes/{dish.Id}",
            DishRequest(second.Id, usedPhoto) with { Name = "Куриный суп" }, Cancellation);

        await AssertErrorAsync(response, HttpStatusCode.Conflict, "dish.photo.in_use");
        var unchanged = await GetDishAsync(_client, dish.Id);
        unchanged.Name.Should().Be(dish.Name);
        unchanged.PhotoId.Should().Be(originalPhoto);
        unchanged.Ingredients.Should().Equal(new IngredientDto(first.Id, first.Name, 30m));
    }

    [Fact]
    public async Task Photo_can_be_kept_and_replaced()
    {
        var product = await SeedProductAsync(factory, "Рис");
        var photoId = Guid.NewGuid();
        var replacementId = Guid.NewGuid();
        var form = DishRequest(product.Id);
        var dish = await SeedDishAsync(factory, form with { PhotoId = photoId });
        factory.AuthService.Role = "Manager";

        using var kept = await _client.PutAsJsonAsync($"/dishes/{dish.Id}", form, Cancellation);
        var afterKeep = await GetDishAsync(_client, dish.Id);
        using var replaced = await _client.PutAsJsonAsync($"/dishes/{dish.Id}", form with { PhotoId = replacementId },
            Cancellation);
        var afterReplace = await GetDishAsync(_client, dish.Id);

        kept.StatusCode.Should().Be(HttpStatusCode.OK);
        replaced.StatusCode.Should().Be(HttpStatusCode.OK);
        afterKeep.PhotoId.Should().Be(photoId);
        afterReplace.PhotoId.Should().Be(replacementId);
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
