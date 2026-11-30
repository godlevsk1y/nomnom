using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Recipes;
using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Infrastructure.Postgres;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;
using static CatalogService.IntegrationTests.Products.ProductResponses;
using static CatalogService.IntegrationTests.Recipes.RecipeResponses;

namespace CatalogService.IntegrationTests.Recipes;

public sealed class RecipeLifecycleTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Dish_deletion_and_recipe_write_follow_the_dish_lock_order(bool edit, bool recipeFirst)
    {
        var dishId = await SeedDishForRecipeAsync(factory);
        factory.AuthService.Role = "Administrator";
        var existing = await SeedRecipeAsync(factory, dishId);
        var recipeUrl = $"{RecipesUrl}/{existing.Id}";
        var form = new CreateRecipeRequest("Рецепт", "Варить.", dishId);

        // Queue both HTTP requests behind one dish row lock to exercise both processing orders.
        var dataSource = factory.Services.GetRequiredService<NpgsqlDataSource>();
        await using var connection = await dataSource.OpenConnectionAsync(Cancellation);
        await using var transaction = await connection.BeginTransactionAsync(Cancellation);
        await using (var block = new NpgsqlCommand("SELECT id FROM dishes WHERE id = $1 FOR UPDATE", connection, transaction))
        {
            block.Parameters.AddWithValue(dishId);
            await block.ExecuteScalarAsync(Cancellation);
        }

        Task<HttpResponseMessage> WriteRecipeAsync() => edit
            ? _client.PutAsJsonAsync(recipeUrl, form, Cancellation)
            : _client.PostAsJsonAsync(RecipesUrl, form, Cancellation);

        Task<HttpResponseMessage> DeleteDishAsync() => _client.DeleteAsync($"/dishes/{dishId}", Cancellation);

        var first = recipeFirst ? WriteRecipeAsync() : DeleteDishAsync();
        await WaitForDishLockWaitersAsync(dataSource, connection.ProcessID, 1);
        var second = recipeFirst ? DeleteDishAsync() : WriteRecipeAsync();
        await WaitForDishLockWaitersAsync(dataSource, connection.ProcessID, 2);
        await transaction.CommitAsync(Cancellation);

        using var write = await (recipeFirst ? first : second);
        using var delete = await (recipeFirst ? second : first);
        delete.StatusCode.Should().Be(HttpStatusCode.OK);

        if (recipeFirst)
        {
            write.StatusCode.Should().Be(edit ? HttpStatusCode.OK : HttpStatusCode.Created);
            var saved = await ReadAsync<RecipeDto>(write);
            var stored = await FindRecipeAsync(saved.Id, Cancellation);
            stored.Should().NotBeNull();
            stored!.DeletedAt.Should().Be(factory.Clock.UtcNow.UtcDateTime);
            stored.PreparationText.Value.Should().Be("Варить.");
            using var savedRecipe = await _client.GetAsync($"{RecipesUrl}/{saved.Id}", Cancellation);
            await AssertErrorAsync(savedRecipe, HttpStatusCode.NotFound, "recipe.not_found");
        }
        else if (edit)
        {
            await AssertErrorAsync(write, HttpStatusCode.NotFound, "recipe.not_found");
        }
        else
        {
            await AssertErrorAsync(write, HttpStatusCode.BadRequest, "recipe.dish_unavailable");
        }

        using var details = await _client.GetAsync(recipeUrl, Cancellation);
        await AssertErrorAsync(details, HttpStatusCode.NotFound, "recipe.not_found");
        using var list = await _client.GetAsync(RecipesUrl, Cancellation);
        (await ReadAsync<RecipeListItemDto[]>(list)).Should().BeEmpty();
    }

    [Fact]
    public async Task Cleanup_keeps_each_recipes_own_336_hour_retention_after_dish_deletion()
    {
        var dishId = await SeedDishForRecipeAsync(factory);
        factory.AuthService.Role = "Administrator";
        var marker = await SeedRecipeAsync(factory, dishId);
        var earlier = await SeedRecipeAsync(factory, dishId);
        var later = await SeedRecipeAsync(factory, dishId);

        var deletionTime = factory.Clock.UtcNow;
        factory.Clock.UtcNow = deletionTime.AddHours(-2);
        using var deletedMarker = await _client.DeleteAsync($"{RecipesUrl}/{marker.Id}", Cancellation);
        deletedMarker.StatusCode.Should().Be(HttpStatusCode.OK);

        factory.Clock.UtcNow = deletionTime;
        using var deletedEarlier = await _client.DeleteAsync($"{RecipesUrl}/{earlier.Id}", Cancellation);
        deletedEarlier.StatusCode.Should().Be(HttpStatusCode.OK);

        factory.Clock.UtcNow = deletionTime.AddHours(1);
        using var repeated = await _client.DeleteAsync($"{RecipesUrl}/{earlier.Id}", Cancellation);
        await AssertErrorAsync(repeated, HttpStatusCode.NotFound, "recipe.not_found");
        using var deletedDish = await _client.DeleteAsync($"/dishes/{dishId}", Cancellation);
        deletedDish.StatusCode.Should().Be(HttpStatusCode.OK);

        factory.Clock.UtcNow = deletionTime.AddHours(335);
        await RunCleanupAndWaitForRemovalAsync(marker.Id);
        (await FindRecipeAsync(earlier.Id, Cancellation)).Should().NotBeNull();
        (await FindRecipeAsync(later.Id, Cancellation)).Should().NotBeNull();

        factory.Clock.UtcNow = deletionTime.AddHours(336);
        await RunCleanupAndWaitForRemovalAsync(earlier.Id);
        (await FindRecipeAsync(later.Id, Cancellation)).Should().NotBeNull();

        factory.Clock.UtcNow = deletionTime.AddHours(337);
        await RunCleanupAndWaitForRemovalAsync(later.Id);
    }

    private static async Task WaitForDishLockWaitersAsync(
        NpgsqlDataSource dataSource, int lockOwnerPid, long expected)
    {
        await using var command = dataSource.CreateCommand("""
            WITH RECURSIVE blocked(pid) AS (
                SELECT $1::integer
                UNION
                SELECT activity.pid
                FROM pg_stat_activity activity
                JOIN blocked ON blocked.pid = ANY(pg_blocking_pids(activity.pid))
                WHERE activity.wait_event_type = 'Lock'
            )
            SELECT count(*) - 1 FROM blocked
            """);
        command.Parameters.AddWithValue(lockOwnerPid);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(2));

        while ((long)(await command.ExecuteScalarAsync(deadline.Token))! < expected)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), deadline.Token);
        }
    }

    private async Task RunCleanupAndWaitForRemovalAsync(Guid recipeId)
    {
        // A fresh host runs the real cleanup service on startup against the same database.
        await using var cleanupHost = factory.WithWebHostBuilder(_ => { });
        using var client = cleanupHost.CreateClient();
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));

        while (await FindRecipeAsync(recipeId, deadline.Token) is not null)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), deadline.Token);
        }
    }

    private async Task<Recipe?> FindRecipeAsync(Guid recipeId, CancellationToken cancellationToken)
    {
        // HTTP hides soft-deleted rows, so inspect PostgreSQL to verify permanent removal.
        await using var scope = factory.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<CatalogServiceDbContext>();
        var id = RecipeId.Create(recipeId).Value;
        return await context.Recipes.SingleOrDefaultAsync(recipe => recipe.Id == id, cancellationToken);
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
