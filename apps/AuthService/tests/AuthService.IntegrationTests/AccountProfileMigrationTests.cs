using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AuthService.Contracts.Accounts;
using AuthService.Domain.Models;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Postgres;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AuthService.IntegrationTests;

public sealed class AccountProfileMigrationTests : IClassFixture<AuthServiceTestWebFactory>, IAsyncLifetime
{
    private readonly AuthServiceTestWebFactory _factory;
    private readonly HttpClient _client;

    public AccountProfileMigrationTests(AuthServiceTestWebFactory factory)
    {
        _factory = factory;
        _client = factory.CreateRegistrationClient();
    }

    public async ValueTask InitializeAsync() => await _factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task Adding_Profile_fields_preserves_existing_Account_credentials_role_and_session()
    {
        const string password = "Legacy1!";
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        await db.Database.MigrateAsync("20261120064336_CreateSessions", cancellationToken);

        var account = Account.Create(Login.Create("legacy01").Value,
            Name.Create("Анна", "Иванова").Value, AccountRole.Administrator);
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Account>>();
        var passwordHash = hasher.HashPassword(account, password);
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var session = Session.Create(account.Id, SHA256.HashData(Encoding.UTF8.GetBytes(token)),
            _factory.Time.UtcNow.UtcDateTime);

        // Seed the schema that existed before the Profile migration.
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO accounts (id, login, first_name, last_name, password_hash, role, state)
            VALUES ({account.Id}, {account.Login.Value}, {account.Name.FirstName}, {account.Name.LastName},
                    {passwordHash}, 'Administrator', 'Active')
            """, cancellationToken);
        db.Sessions.Add(session);
        await db.SaveChangesAsync(cancellationToken);

        await db.Database.MigrateAsync(cancellationToken);

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var sessionResponse = await _client.GetAsync("/session", cancellationToken);
        sessionResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var sessionResult = (await sessionResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken))
            .GetProperty("result");
        sessionResult.GetProperty("sessionId").GetGuid().Should().Be(session.Id);
        sessionResult.GetProperty("accountId").GetGuid().Should().Be(account.Id);
        sessionResult.GetProperty("expiresAt").GetDateTime().Should().Be(session.ExpiresAt);

        using var details = await _client.GetAsync($"/accounts/{account.Id}", cancellationToken);
        details.StatusCode.Should().Be(HttpStatusCode.OK);
        var detailResult = (await details.Content.ReadFromJsonAsync<JsonElement>(cancellationToken))
            .GetProperty("result");
        detailResult.GetProperty("id").GetGuid().Should().Be(account.Id);
        detailResult.GetProperty("role").GetString().Should().Be("Administrator");
        detailResult.GetProperty("firstName").GetString().Should().Be("Анна");
        detailResult.GetProperty("lastName").GetString().Should().Be("Иванова");
        foreach (var field in new[] { "patronymic", "birthDate", "phoneNumber", "address" })
        {
            detailResult.GetProperty(field).ValueKind.Should().Be(JsonValueKind.Null);
        }

        using var login = await _client.PostAsJsonAsync("/login", new LoginRequest("legacy01", password), cancellationToken);
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginResult = (await login.Content.ReadFromJsonAsync<JsonElement>(cancellationToken)).GetProperty("result");
        loginResult.GetProperty("account").GetProperty("id").GetGuid().Should().Be(account.Id);
        var saved = await db.Accounts.AsNoTracking().SingleAsync(cancellationToken);
        (saved.PasswordHash == passwordHash).Should().BeTrue("the migration must preserve the original credential");
    }
}
