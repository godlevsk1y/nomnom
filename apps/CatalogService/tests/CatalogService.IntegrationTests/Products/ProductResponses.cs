using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CatalogService.Contracts.Products;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using CatalogService.Infrastructure.Postgres;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CatalogService.IntegrationTests.Products;

internal static class ProductResponses
{
    internal const string ProductsUrl = "/products";
    internal static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    internal static async Task<ProductDto> SeedAsync(CatalogServiceTestWebFactory factory, string name)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogServiceDbContext>();
        var product = Product.Create(ProductName.Create(name).Value, ProductNutrients.Create(7.1m, 0.7m, 78.2m).Value,
            factory.AuthService.AccountId, factory.Clock.UtcNow.UtcDateTime);
        db.Products.Add(product);
        await db.SaveChangesAsync(Cancellation);
        return new ProductDto(product.Id.Value, name, 7.1m, 0.7m, 78.2m);
    }

    internal static async Task<ProductDto> CreateAsync(HttpClient client, string name)
    {
        using var response = await client.PostAsJsonAsync(ProductsUrl,
            new SaveProductRequest(name, 7.1m, 0.7m, 78.2m), Cancellation);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        return await ReadAsync<ProductDto>(response);
    }

    internal static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        body.GetProperty("isError").GetBoolean().Should().BeFalse();
        return body.GetProperty("result").Deserialize<T>(JsonSerializerOptions.Web)!;
    }

    internal static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.Should().Be(status);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        body.GetProperty("isError").GetBoolean().Should().BeTrue();
        body.GetProperty("error").GetProperty("messages")[0].GetProperty("code").GetString().Should().Be(code);
    }
}
