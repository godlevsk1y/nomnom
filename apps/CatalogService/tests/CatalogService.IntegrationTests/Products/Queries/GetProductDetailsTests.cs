using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Products;
using CatalogService.Infrastructure.Postgres.Repositories;
using FluentAssertions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.DependencyInjection;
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
        using var permitted = await _client.GetAsync(url, Cancellation);

        await AssertErrorAsync(forbiddenCreate, HttpStatusCode.Forbidden, "access.forbidden");
        await AssertErrorAsync(forbiddenUpdate, HttpStatusCode.Forbidden, "access.forbidden");
        await AssertErrorAsync(forbiddenDelete, HttpStatusCode.Forbidden, "access.forbidden");
        forbiddenUpdate.Headers.GetValues("X-Current-Role").Should().Equal("Chef");
        permitted.StatusCode.Should().Be(HttpStatusCode.OK);

        factory.AuthService.SessionError = Error.ServiceUnavailable(new ErrorMessage("auth.unavailable", "Unavailable"));
        using var outage = await _client.GetAsync(url, Cancellation);
        await AssertErrorAsync(outage, HttpStatusCode.ServiceUnavailable, "session.unavailable");
        outage.Headers.WwwAuthenticate.Should().BeEmpty();

        factory.AuthService.SessionError = null;
        using var recovered = await _client.GetAsync(url, Cancellation);
        recovered.StatusCode.Should().Be(HttpStatusCode.OK);

        factory.AuthService.SessionError = Error.Unauthorized(new ErrorMessage("session.invalid", "Revoked"));
        using var revoked = await _client.GetAsync(url, Cancellation);
        await AssertErrorAsync(revoked, HttpStatusCode.Unauthorized, "session.invalid");
        revoked.Headers.WwwAuthenticate.Should().ContainSingle(header => header.Scheme == "Bearer");
    }

    [Fact]
    public async Task Author_name_tracks_AuthService_and_distinguishes_outage_from_deletion()
    {
        var accountId = factory.AuthService.AccountId;
        var product = await SeedAsync(factory, "Гречка");
        var url = $"{ProductsUrl}/{product.Id}";

        factory.AuthService.AccountNames[accountId] = CatalogAccountDto.Active("Текущее Имя");
        using var active = await _client.GetAsync(url, Cancellation);
        (await ReadAsync<ProductDetailsDto>(active)).Author.DisplayName.Should().Be("Текущее Имя");

        factory.AuthService.AccountNames.Remove(accountId);
        using var unavailable = await _client.GetAsync(url, Cancellation);
        unavailable.StatusCode.Should().Be(HttpStatusCode.OK);
        var availableProduct = await ReadAsync<ProductDetailsDto>(unavailable);
        availableProduct.Name.Should().Be("Гречка");
        availableProduct.Author.Should().Be(new CatalogAccountDto("Unavailable", null, "Сведения об авторе недоступны"));

        factory.AuthService.AccountNames[accountId] = CatalogAccountDto.Deleted();
        using var deleted = await _client.GetAsync(url, Cancellation);
        (await ReadAsync<ProductDetailsDto>(deleted)).Author.Should()
            .Be(new CatalogAccountDto("Deleted", null, "Удалённый пользователь"));
    }

    [Fact]
    public async Task Confirmed_missing_author_stays_deleted_after_reference_cleanup()
    {
        var authorId = factory.AuthService.AccountId;
        var product = await SeedAsync(factory, "Гречка");
        var url = $"{ProductsUrl}/{product.Id}";
        factory.AuthService.AccountId = Guid.NewGuid();
        factory.AuthService.AccountNames[factory.AuthService.AccountId] = CatalogAccountDto.Active("Другой Редактор");
        factory.Clock.UtcNow = factory.Clock.UtcNow.AddMinutes(1);
        using var update = await _client.PutAsJsonAsync(url,
            new SaveProductRequest("Гречка", 7.1m, 0.7m, 78.2m), Cancellation);
        update.StatusCode.Should().Be(HttpStatusCode.OK);
        factory.AuthService.AccountNames[authorId] = new CatalogAccountDto("Missing", null, null);

        using var missing = await _client.GetAsync(url, Cancellation);
        (await ReadAsync<ProductDetailsDto>(missing)).Author.Should().Be(CatalogAccountDto.Deleted());

        factory.AuthService.AccountNames.Remove(authorId);
        using var pendingCleanup = await _client.GetAsync(url, Cancellation);
        (await ReadAsync<ProductDetailsDto>(pendingCleanup)).Author.Should().Be(CatalogAccountDto.Deleted());

        await using var scope = factory.Services.CreateAsyncScope();
        var references = scope.ServiceProvider.GetRequiredService<ProductAccountReferences>();
        (await references.ProcessScheduledAsync(Cancellation)).Should().Be(1);

        using var afterCleanup = await _client.GetAsync(url, Cancellation);
        var details = await ReadAsync<ProductDetailsDto>(afterCleanup);
        details.Author.Should().Be(CatalogAccountDto.Deleted());
        details.LastEditor.DisplayName.Should().Be("Другой Редактор");
        details.LastModifiedAt.Should().Be(factory.Clock.UtcNow.UtcDateTime);
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
