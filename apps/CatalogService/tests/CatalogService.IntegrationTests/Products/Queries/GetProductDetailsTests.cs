using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Products;
using FluentAssertions;
using Godleback.Shared.Kernel.Errors;
using Xunit;
using static CatalogService.IntegrationTests.Products.ProductResponses;

namespace CatalogService.IntegrationTests.Products.Queries;

public sealed class GetProductDetailsTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Fact]
    public async Task Every_request_uses_the_current_session_and_role()
    {
        var product = await SeedAsync(factory, "Гречка");
        var url = $"{ProductsUrl}/{product.Id}";
        factory.AuthService.Role = "Chef";

        using var forbiddenCreate = await _client.PostAsJsonAsync(ProductsUrl, new SaveProductRequest("Рис", 0m, 0m, 0m), Cancellation);
        using var forbiddenUpdate = await _client.PutAsJsonAsync(url, new SaveProductRequest("Рис", 0m, 0m, 0m), Cancellation);
        using var forbiddenDelete = await _client.DeleteAsync(url, Cancellation);
        using var forbiddenRead = await _client.GetAsync(url, Cancellation);

        await AssertErrorAsync(forbiddenCreate, HttpStatusCode.Forbidden, "access.forbidden");
        await AssertErrorAsync(forbiddenUpdate, HttpStatusCode.Forbidden, "access.forbidden");
        await AssertErrorAsync(forbiddenDelete, HttpStatusCode.Forbidden, "access.forbidden");
        await AssertErrorAsync(forbiddenRead, HttpStatusCode.Forbidden, "access.forbidden");
        forbiddenUpdate.Headers.GetValues("X-Current-Role").Should().Equal("Chef");

        factory.AuthService.SessionError = Error.ServiceUnavailable(new ErrorMessage("auth.unavailable", "Unavailable"));
        using var outage = await _client.GetAsync(url, Cancellation);
        await AssertErrorAsync(outage, HttpStatusCode.ServiceUnavailable, "session.unavailable");
        outage.Headers.WwwAuthenticate.Should().BeEmpty();

        factory.AuthService.SessionError = null;
        factory.AuthService.Role = "Manager";
        using var recovered = await _client.GetAsync(url, Cancellation);
        recovered.StatusCode.Should().Be(HttpStatusCode.OK);

        factory.AuthService.SessionError = Error.Unauthorized(new ErrorMessage("session.invalid", "Revoked"));
        using var revoked = await _client.GetAsync(url, Cancellation);
        await AssertErrorAsync(revoked, HttpStatusCode.Unauthorized, "session.invalid");
        revoked.Headers.WwwAuthenticate.Should().ContainSingle(header => header.Scheme == "Bearer");
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
