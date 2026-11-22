using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AuthService.Contracts.Accounts;
using AuthService.Domain.Models;
using AuthService.Infrastructure.Postgres;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AuthService.IntegrationTests.Accounts.Queries;

public sealed class AccountNameTests(AuthServiceTestWebFactory factory)
    : IClassFixture<AuthServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateRegistrationClient();

    [Fact]
    public async Task Chef_can_look_up_a_name_and_only_gets_the_state_after_deletion()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var authorId = await RegisterAsync("author01");
        await RegisterAsync("viewer01");
        var url = $"/internal/account-names/{authorId}";
        using var anonymous = await _client.GetAsync(url, cancellationToken);
        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var login = await _client.PostAsJsonAsync("/login", new LoginRequest("viewer01", "Secret1!"), cancellationToken);
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        var session = await login.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", session.GetProperty("result").GetProperty("token").GetString());

        using var active = await _client.GetAsync(url, cancellationToken);
        (await ReadAsync(active)).Should().Be(new AccountNameDto(authorId, "Active", "Анна Иванова"));

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        var author = await database.Accounts.SingleAsync(account => account.Id == authorId, cancellationToken);
        database.Entry(author).Property(account => account.State).CurrentValue = AccountState.Deleted;
        await database.SaveChangesAsync(cancellationToken);

        using var deleted = await _client.GetAsync(url, cancellationToken);
        (await ReadAsync(deleted)).Should().Be(new AccountNameDto(authorId, "Deleted", null));

        database.Accounts.Remove(author);
        await database.SaveChangesAsync(cancellationToken);
        using var missing = await _client.GetAsync(url, cancellationToken);
        (await ReadAsync(missing)).Should().Be(new AccountNameDto(authorId, "Missing", null));
    }

    private async Task<Guid> RegisterAsync(string login)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var response = await _client.PostAsJsonAsync("/register",
            new RegisterAccountRequest("Анна", "Иванова", login, "Secret1!", "Secret1!"), cancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        return envelope.GetProperty("result").GetProperty("id").GetGuid();
    }

    private static async Task<AccountNameDto?> ReadAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
        var result = envelope.GetProperty("result");
        result.EnumerateObject().Select(property => property.Name)
            .Should().BeEquivalentTo(["id", "state", "displayName"]);
        return result.Deserialize<AccountNameDto>(JsonSerializerOptions.Web);
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
