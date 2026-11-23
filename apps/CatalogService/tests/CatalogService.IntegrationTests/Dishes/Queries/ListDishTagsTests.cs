using System.Net;
using CatalogService.Contracts.Dishes;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Products.ProductResponses;

namespace CatalogService.IntegrationTests.Dishes.Queries;

public sealed class ListDishTagsTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Fact]
    public async Task Chef_can_read_predefined_categories_and_bases()
    {
        factory.AuthService.Role = "Chef";
        using var response = await _client.GetAsync("/dishes/tags", Cancellation);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var tags = await ReadAsync<DishTagsDto>(response);
        tags.Categories.Should().Contain(tag => tag.Name == "Супы");
        tags.Bases.Should().Contain(tag => tag.Name == "Птица");
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
