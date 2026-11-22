using System.Net;
using CatalogService.Contracts.Products;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Products.ProductResponses;

namespace CatalogService.IntegrationTests.Products.Queries;

public sealed class ListProductsTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Fact]
    public async Task Manager_gets_sorted_active_products_and_Chef_cannot_read_the_list()
    {
        await SeedAsync(factory, "Чёрный рис");
        var deleted = await SeedAsync(factory, "Бурый рис");
        await SeedAsync(factory, "гречка");
        await SeedAsync(factory, "Абрикос");
        using var deletion = await _client.DeleteAsync($"{ProductsUrl}/{deleted.Id}", Cancellation);
        deletion.StatusCode.Should().Be(HttpStatusCode.OK);

        using var response = await _client.GetAsync(ProductsUrl, Cancellation);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var products = await ReadAsync<ProductDto[]>(response);
        products.Select(product => product.Name).Should().Equal("Абрикос", "гречка", "Чёрный рис");

        factory.AuthService.Role = "Chef";
        using var forbidden = await _client.GetAsync(ProductsUrl, Cancellation);
        await AssertErrorAsync(forbidden, HttpStatusCode.Forbidden, "access.forbidden");
    }

    [Fact]
    public async Task Search_matches_literal_name_fragments_without_regard_to_case()
    {
        var match = await SeedAsync(factory, "Творог 5%");
        await SeedAsync(factory, "Творог 50");
        await SeedAsync(factory, "Молоко 5%");

        using var matching = await _client.GetAsync($"{ProductsUrl}?search=вОрОг%205%25", Cancellation);
        using var empty = await _client.GetAsync($"{ProductsUrl}?search=масло", Cancellation);

        (await ReadAsync<ProductDto[]>(matching)).Should().Equal(match);
        (await ReadAsync<ProductDto[]>(empty)).Should().BeEmpty();
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
