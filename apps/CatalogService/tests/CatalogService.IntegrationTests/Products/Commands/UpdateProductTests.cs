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
    public async Task Administrator_replaces_all_values_and_keeps_the_original_author()
    {
        var authorId = factory.AuthService.AccountId;
        factory.AuthService.AccountNames[authorId] = CatalogAccountDto.Active("Первый Автор");
        var product = await SeedAsync(factory, "Рис сухой");
        var editorId = Guid.NewGuid();
        factory.AuthService.AccountId = editorId;
        factory.AuthService.Role = "Administrator";
        factory.AuthService.AccountNames[editorId] = CatalogAccountDto.Active("Второй Редактор");
        factory.Clock.UtcNow = factory.Clock.UtcNow.AddMinutes(1);
        var url = $"{ProductsUrl}/{product.Id}";

        using var update = await _client.PutAsJsonAsync(url,
            new { Name = "Рис варёный", Protein = 2.6m, Fat = 0.4m, Carbohydrates = 28.2m, AuthorId = editorId },
            Cancellation);

        update.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadAsync<ProductDto>(update)).Should().Be(new ProductDto(product.Id, "Рис варёный", 2.6m, 0.4m, 28.2m));
        using var response = await _client.GetAsync(url, Cancellation);
        var details = await ReadAsync<ProductDetailsDto>(response);
        details.Author.DisplayName.Should().Be("Первый Автор");
        details.LastEditor.DisplayName.Should().Be("Второй Редактор");
        details.LastModifiedAt.Should().Be(factory.Clock.UtcNow.UtcDateTime);
        details.CreatedAt.Should().Be(factory.Clock.UtcNow.AddMinutes(-1).UtcDateTime);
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
