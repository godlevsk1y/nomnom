using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Products;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Products.ProductResponses;

namespace CatalogService.IntegrationTests.Products.Commands;

public sealed class UpdateProductTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Fact]
    public async Task Administrator_replaces_all_editable_values()
    {
        var product = await SeedAsync(factory, "Рис сухой");
        factory.AuthService.Role = "Administrator";
        var url = $"{ProductsUrl}/{product.Id}";

        using var update = await _client.PutAsJsonAsync(url,
            new SaveProductRequest("Рис варёный", 2.6m, 0.4m, 28.2m),
            Cancellation);

        update.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadAsync<ProductDto>(update)).Should().Be(new ProductDto(product.Id, "Рис варёный", 2.6m, 0.4m, 28.2m));
        using var response = await _client.GetAsync(url, Cancellation);
        (await ReadAsync<ProductDto>(response)).Should().Be(new ProductDto(product.Id, "Рис варёный", 2.6m, 0.4m, 28.2m));
    }

    [Fact]
    public async Task Rejected_updates_preserve_all_product_values()
    {
        await SeedAsync(factory, "Рис варёный");
        var product = await SeedAsync(factory, "Рис сухой");
        var url = $"{ProductsUrl}/{product.Id}";

        using var conflict = await _client.PutAsJsonAsync(url,
            new SaveProductRequest(" рис  варёный ", 0m, 0m, 0m), Cancellation);
        using var invalid = await _client.PutAsJsonAsync(url,
            new SaveProductRequest("Другое", 80m, 20m, 0.01m), Cancellation);

        await AssertErrorAsync(conflict, HttpStatusCode.Conflict, "product.name.conflict");
        await AssertErrorAsync(invalid, HttpStatusCode.BadRequest, "product.nutrients.total_exceeded");
        using var response = await _client.GetAsync(url, Cancellation);
        (await ReadAsync<ProductDto>(response)).Should().Be(product);
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
