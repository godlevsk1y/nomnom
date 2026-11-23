using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Dishes;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Dishes.DishResponses;
using static CatalogService.IntegrationTests.Products.ProductResponses;

namespace CatalogService.IntegrationTests.Dishes.Commands;

public sealed class CreateDishTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Fact]
    public async Task Manager_creates_dish_with_a_photo_id_and_ingredients()
    {
        var product = await SeedProductAsync(factory, "Рис");
        factory.AuthService.Role = "Manager";
        var photoId = Guid.NewGuid();

        using var response = await _client.PostAsJsonAsync("/dishes",
            DishRequest(product.Id, photoId: photoId) with { Name = "  Рисовая каша  " }, Cancellation);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var dish = await ReadAsync<DishDto>(response);
        dish.Name.Should().Be("Рисовая каша");
        dish.PhotoId.Should().Be(photoId);
        dish.AuthorId.Should().NotBeNull();
        dish.LastEditorId.Should().Be(dish.AuthorId);
        response.Headers.Location!.ToString().Should().Be($"/dishes/{dish.Id}");
    }

    [Fact]
    public async Task Invalid_tags_or_ingredients_leave_no_dish()
    {
        var product = await SeedProductAsync(factory, "Рис");
        var deletedProduct = await SeedProductAsync(factory, "Мука", deleted: true);
        factory.AuthService.Role = "Manager";
        var form = DishRequest(product.Id);
        (SaveDishRequest Request, string Error)[] invalidForms =
        [
            (form with { CategoryId = Guid.NewGuid() }, "dish.category.not_found"),
            (form with { BaseId = Guid.NewGuid() }, "dish.base.not_found"),
            (form with { Ingredients = [] }, "dish.ingredients.required"),
            (form with { Ingredients = [null] }, "dish.ingredient.required"),
            (form with { Ingredients = [new(product.Id, 30m), new(product.Id, 10m)] },
                "dish.ingredients.duplicate_product"),
            (form with { Ingredients = [new(deletedProduct.Id, 30m)] }, "dish.ingredient.product_unavailable"),
            (form with { Ingredients = [new(Guid.NewGuid(), 30m)] }, "dish.ingredient.product_unavailable"),
            (form with { Ingredients = [new(product.Id, 0m)] }, "catalog.grams.invalid"),
        ];

        foreach (var (request, error) in invalidForms)
        {
            using var response = await _client.PostAsJsonAsync("/dishes", request, Cancellation);
            await AssertErrorAsync(response, HttpStatusCode.BadRequest, error);
        }

        using var list = await _client.GetAsync("/dishes", Cancellation);
        (await ReadAsync<DishDto[]>(list)).Should().BeEmpty();
    }

    [Fact]
    public async Task Dish_creation_and_product_deletion_have_a_sequential_outcome()
    {
        var product = await SeedProductAsync(factory, "Рис");
        factory.AuthService.Role = "Administrator";

        var creation = _client.PostAsJsonAsync("/dishes", DishRequest(product.Id), Cancellation);
        var deletion = _client.DeleteAsync($"/products/{product.Id}", Cancellation);
        using var created = await creation;
        using var deleted = await deletion;

        if (created.StatusCode == HttpStatusCode.Created)
        {
            await AssertErrorAsync(deleted, HttpStatusCode.Conflict, "product.in_use");
            var dish = await ReadAsync<DishDto>(created);
            (await GetDishAsync(_client, dish.Id)).Ingredients.Should().ContainSingle();
        }
        else
        {
            deleted.StatusCode.Should().Be(HttpStatusCode.OK);
            await AssertErrorAsync(created, HttpStatusCode.BadRequest, "dish.ingredient.product_unavailable");
            using var list = await _client.GetAsync("/dishes", Cancellation);
            (await ReadAsync<DishDto[]>(list)).Should().BeEmpty();
        }
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
