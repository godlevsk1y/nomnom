using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Products;
using static CatalogService.IntegrationTests.Products.ProductResponses;
using FluentAssertions;
using Xunit;

namespace CatalogService.IntegrationTests.Products.Commands;

public sealed class CreateProductTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Fact]
    public async Task Manager_creates_product_and_can_read_it_at_the_returned_location()
    {
        var token = TestContext.Current.CancellationToken;
        using var created = await _client.PostAsJsonAsync("/products",
            new { Name = "  Рис  сухой  ", Protein = 7.1m, Fat = 0.7m, Carbohydrates = 78.2m }, token);

        created.StatusCode.Should().Be(HttpStatusCode.Created);
        created.Headers.Location.Should().NotBeNull();

        using var details = await _client.GetAsync(created.Headers.Location, token);
        details.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await details.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(token);
        var product = body.GetProperty("result");
        product.GetProperty("name").GetString().Should().Be("Рис сухой");
        product.GetProperty("protein").GetDecimal().Should().Be(7.1m);
        product.GetProperty("fat").GetDecimal().Should().Be(0.7m);
        product.GetProperty("carbohydrates").GetDecimal().Should().Be(78.2m);
    }

    [Theory]
    [InlineData("", 1.0, 2.0, 3.0, "catalog.name.invalid")]
    [InlineData("Рис\nсухой", 1.0, 2.0, 3.0, "catalog.name.invalid")]
    [InlineData("Рис\0сухой", 1.0, 2.0, 3.0, "catalog.name.invalid")]
    [InlineData("Рис", null, 2.0, 3.0, "product.nutrients.required")]
    [InlineData("Рис", 1.0, null, 3.0, "product.nutrients.required")]
    [InlineData("Рис", 1.0, 2.0, null, "product.nutrients.required")]
    [InlineData("Рис", -1.0, 2.0, 3.0, "product.nutrients.invalid")]
    [InlineData("Рис", 1.0, 100.01, 3.0, "product.nutrients.invalid")]
    [InlineData("Рис", 1.0, 2.0, 3.001, "product.nutrients.invalid")]
    [InlineData("Рис", 50.0, 1.0, 49.01, "product.nutrients.total_exceeded")]
    public async Task Rejects_invalid_product_without_saving(
        string name, double? protein, double? fat, double? carbohydrates, string code)
    {
        using var response = await _client.PostAsJsonAsync(ProductsUrl,
            new SaveProductRequest(name, ToDecimal(protein), ToDecimal(fat), ToDecimal(carbohydrates)), Cancellation);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, code);
        using var list = await _client.GetAsync(ProductsUrl, Cancellation);
        (await ReadAsync<ProductDto[]>(list)).Should().BeEmpty();
    }

    [Fact]
    public async Task Concurrent_equivalent_names_allow_one_save()
    {
        var responses = await Task.WhenAll(
            _client.PostAsJsonAsync(ProductsUrl, new SaveProductRequest("Рис сухой", 1m, 2m, 3m), Cancellation),
            _client.PostAsJsonAsync(ProductsUrl, new SaveProductRequest("  рИс  сУхой ", 3m, 2m, 1m), Cancellation));

        try
        {
            responses.Select(response => response.StatusCode).Should()
                .BeEquivalentTo([HttpStatusCode.Created, HttpStatusCode.Conflict]);
            var conflict = responses.Single(response => response.StatusCode == HttpStatusCode.Conflict);
            await AssertErrorAsync(conflict, HttpStatusCode.Conflict, "product.name.conflict");
            using var list = await _client.GetAsync(ProductsUrl, Cancellation);
            (await ReadAsync<ProductDto[]>(list)).Should().ContainSingle();
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }
    }

    private static decimal? ToDecimal(double? value) => (decimal?)value;

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
