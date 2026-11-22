using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Products;
using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using CatalogService.Infrastructure.Postgres;
using CatalogService.Infrastructure.Postgres.Repositories;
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

        using var response = await _client.DeleteAsync(url, Cancellation);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadAsync<DeleteProductResponse>(response)).Should().Be(new DeleteProductResponse(product.Id, true));
        using var details = await _client.GetAsync(url, Cancellation);
        await AssertErrorAsync(details, HttpStatusCode.NotFound, "product.not_found");
        using var update = await _client.PutAsJsonAsync(url, new SaveProductRequest("Сыр", 0m, 0m, 0m), Cancellation);
        await AssertErrorAsync(update, HttpStatusCode.NotFound, "product.not_found");
        var replacement = await CreateAsync(_client, "молоко");
        replacement.Id.Should().NotBe(product.Id);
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

    [Fact]
    public async Task Retention_counts_from_the_observed_commit_and_retries_keep_the_deletion_time()
    {
        var product = await SeedAsync(factory, "Гречка");
        var url = $"{ProductsUrl}/{product.Id}";
        var deletedAt = factory.Clock.UtcNow;
        using var deleted = await _client.DeleteAsync(url, Cancellation);
        deleted.StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Clock.UtcNow = deletedAt.AddHours(2);
        (await PurgeAsync()).Should().Be(0);
        var deadline = factory.Clock.UtcNow.AddHours(336);
        factory.Clock.UtcNow = deletedAt.AddHours(24);

        using var repeated = await _client.DeleteAsync(url, Cancellation);

        await AssertErrorAsync(repeated, HttpStatusCode.NotFound, "product.not_found");
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogServiceDbContext>();
        var originalDeletion = await database.Products.Select(row => row.DeletedAt).SingleAsync(Cancellation);
        originalDeletion.Should().Be(deletedAt.UtcDateTime);

        factory.Clock.UtcNow = deadline.AddTicks(-10);
        (await PurgeAsync()).Should().Be(0);
        factory.Clock.UtcNow = deadline;
        (await PurgeAsync()).Should().Be(1);
        (await PurgeAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Background_worker_purges_an_eligible_product()
    {
        var product = await SeedAsync(factory, "Гречка");
        using var deleted = await _client.DeleteAsync($"{ProductsUrl}/{product.Id}", Cancellation);
        deleted.StatusCode.Should().Be(HttpStatusCode.OK);
        var observedAt = factory.Clock.UtcNow;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        await factory.Clock.TickMaintenanceAsync(timeout.Token);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogServiceDbContext>();
        while (!await database.Products.AnyAsync(row => row.DeletionObservedAt == observedAt.UtcDateTime, timeout.Token))
        {
            await Task.Delay(25, timeout.Token);
        }

        factory.Clock.UtcNow = observedAt.AddHours(336);
        await factory.Clock.TickMaintenanceAsync(timeout.Token);
        while (await database.Products.AnyAsync(timeout.Token))
        {
            await Task.Delay(25, timeout.Token);
        }

        (await database.Products.CountAsync(Cancellation)).Should().Be(0);
    }

    private async Task AddIngredientAsync(Guid productId)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogServiceDbContext>();
        var category = await database.Categories.FirstAsync(Cancellation);
        var @base = await database.Bases.FirstAsync(Cancellation);
        var dish = Dish.Create(CatalogName.Create("Рисовая каша").Value,
            category.Id, @base.Id, Grams.Create(100m).Value);
        database.Dishes.Add(dish);
        database.Ingredients.Add(new Ingredient(dish.Id, ProductId.Create(productId).Value, Grams.Create(50m).Value));
        await database.SaveChangesAsync(Cancellation);
    }

    private async Task<int> PurgeAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var retention = scope.ServiceProvider.GetRequiredService<ProductRetention>();
        return await retention.PurgeExpiredAsync(Cancellation);
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
