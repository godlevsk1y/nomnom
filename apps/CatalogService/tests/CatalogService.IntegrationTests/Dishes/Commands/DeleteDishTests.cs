using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Dishes;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Dishes.DishResponses;
using static CatalogService.IntegrationTests.Products.ProductResponses;

namespace CatalogService.IntegrationTests.Dishes.Commands;

public sealed class DeleteDishTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Fact]
    public async Task Delete_hides_dish_but_retains_ingredients()
    {
        var product = await SeedProductAsync(factory, "Рис");
        factory.AuthService.Role = "Administrator";
        var form = DishRequest(product.Id, Guid.NewGuid());
        var dish = await SeedDishAsync(factory, form);

        using var deleted = await _client.DeleteAsync($"/dishes/{dish.Id}", Cancellation);
        using var lookup = await _client.GetAsync($"/dishes/{dish.Id}", Cancellation);
        using var list = await _client.GetAsync("/dishes", Cancellation);
        using var repeated = await _client.DeleteAsync($"/dishes/{dish.Id}", Cancellation);
        using var editDeleted = await _client.PutAsJsonAsync($"/dishes/{dish.Id}", form, Cancellation);
        using var deleteProduct = await _client.DeleteAsync($"/products/{product.Id}", Cancellation);

        deleted.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadAsync<DishDto[]>(list)).Should().BeEmpty();
        await AssertErrorAsync(lookup, HttpStatusCode.NotFound, "dish.not_found");
        await AssertErrorAsync(repeated, HttpStatusCode.NotFound, "dish.not_found");
        await AssertErrorAsync(editDeleted, HttpStatusCode.NotFound, "dish.not_found");
        await AssertErrorAsync(deleteProduct, HttpStatusCode.Conflict, "product.in_use");
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
