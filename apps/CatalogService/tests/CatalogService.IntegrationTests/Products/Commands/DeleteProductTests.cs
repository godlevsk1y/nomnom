using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Products;
using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using CatalogService.Infrastructure.Postgres;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using static CatalogService.IntegrationTests.Products.ProductResponses;

namespace CatalogService.IntegrationTests.Products.Commands;

public sealed class DeleteProductTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Fact]
    public async Task Soft_deletion_hides_the_product_and_releases_its_name()
    {
        var product = await SeedAsync(factory, "Молоко");
        var url = $"{ProductsUrl}/{product.Id}";

        var deletedAt = factory.Clock.UtcNow;
        using var response = await _client.DeleteAsync(url, Cancellation);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadAsync<DeleteProductResponse>(response)).Should().Be(new DeleteProductResponse(product.Id, true));
        using var details = await _client.GetAsync(url, Cancellation);
        await AssertErrorAsync(details, HttpStatusCode.NotFound, "product.not_found");
        using var update = await _client.PutAsJsonAsync(url, new SaveProductRequest("Сыр", 0m, 0m, 0m), Cancellation);
        await AssertErrorAsync(update, HttpStatusCode.NotFound, "product.not_found");
        var replacement = await CreateAsync(_client, "молоко");
        replacement.Id.Should().NotBe(product.Id);

        factory.Clock.UtcNow = deletedAt.AddDays(30);
        using var repeated = await _client.DeleteAsync(url, Cancellation);
        await AssertErrorAsync(repeated, HttpStatusCode.NotFound, "product.not_found");

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogServiceDbContext>();
        var productId = ProductId.Create(product.Id).Value;
        var retained = await database.Products.SingleAsync(row => row.Id == productId, Cancellation);
        retained.DeletedAt.Should().Be(deletedAt.UtcDateTime);
        retained.Name.Value.Should().Be("Молоко");
    }

    [Fact]
    public async Task Retained_ingredient_blocks_deletion()
    {
        var product = await SeedAsync(factory, "Рис");
        await AddIngredientAsync(product.Id);
        var url = $"{ProductsUrl}/{product.Id}";

        using var response = await _client.DeleteAsync(url, Cancellation);

        await AssertErrorAsync(response, HttpStatusCode.Conflict, "product.in_use");
        using var details = await _client.GetAsync(url, Cancellation);
        details.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task AddIngredientAsync(Guid productId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogServiceDbContext>();
        var category = await database.Categories.FirstAsync(Cancellation);
        var @base = await database.Bases.FirstAsync(Cancellation);
        var dish = Dish.Create(CatalogName.Create("Рисовая каша").Value,
            category.Id, @base.Id, Grams.Create(100m).Value, Guid.NewGuid(), factory.Clock.UtcNow.UtcDateTime);
        database.Dishes.Add(dish);
        database.Ingredients.Add(new Ingredient(dish.Id, ProductId.Create(productId).Value, Grams.Create(50m).Value));
        await database.SaveChangesAsync(Cancellation);
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
