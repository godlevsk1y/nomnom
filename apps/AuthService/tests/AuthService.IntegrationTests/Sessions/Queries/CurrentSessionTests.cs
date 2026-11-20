using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AuthService.Contracts.Accounts;
using AuthService.Domain.Models;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Postgres;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AuthService.IntegrationTests.Sessions.Queries;

public sealed class CurrentSessionTests : IClassFixture<AuthServiceTestWebFactory>, IAsyncLifetime
{
    private readonly AuthServiceTestWebFactory _factory;
    private readonly HttpClient _client;

    public CurrentSessionTests(AuthServiceTestWebFactory factory)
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
    public async Task A_valid_session_returns_its_identity_deadline_and_current_Account_without_secrets()
    {
        var token = await SignInAsync();
        using var request = SessionRequest(HttpMethod.Get, token);

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("isError").GetBoolean().Should().BeFalse();
        var result = body.RootElement.GetProperty("result");
        result.GetProperty("sessionId").GetGuid().Should().NotBeEmpty();
        result.GetProperty("accountId").GetGuid().Should().NotBeEmpty();
        result.GetProperty("expiresAt").GetDateTime().Should().Be(new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc));
        result.GetProperty("login").GetString().Should().Be("chef01");
        result.GetProperty("firstName").GetString().Should().Be("Анна");
        result.GetProperty("lastName").GetString().Should().Be("Иванова");
        result.GetProperty("role").GetString().Should().Be("Chef");
        body.RootElement.GetRawText().Should().NotContain(token).And.NotContain("tokenHash").And.NotContain("password");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Basic abc")]
    [InlineData("Bearer")]
    [InlineData("Bearer bad-token")]
    [InlineData("Bearer aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("Bearer aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa+")]
    public async Task Missing_malformed_and_unknown_tokens_return_an_authentication_error(string? authorization)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/session");
        if (authorization is not null) request.Headers.TryAddWithoutValidation("Authorization", authorization);

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.Should().ContainSingle(header => header.Scheme == "Bearer");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("error").GetProperty("type").GetString().Should().Be("Unauthorized");
        body.RootElement.GetProperty("error").GetProperty("messages")[0].GetProperty("code").GetString().Should().Be("session.invalid");
    }

    [Fact]
    public async Task Activity_does_not_extend_the_deadline_and_the_session_expires_exactly_at_720_hours()
    {
        var token = await SignInAsync();
        var deadline = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);
        _factory.Time.UtcNow = deadline.AddDays(-1);
        using var activeRequest = SessionRequest(HttpMethod.Get, token);
        using var active = await _client.SendAsync(activeRequest, TestContext.Current.CancellationToken);
        active.StatusCode.Should().Be(HttpStatusCode.OK);
        using var activeBody = JsonDocument.Parse(await active.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var sessionId = activeBody.RootElement.GetProperty("result").GetProperty("sessionId").GetGuid();

        _factory.Time.UtcNow = deadline.AddTicks(-10);
        using var beforeRequest = SessionRequest(HttpMethod.Get, token);
        using var before = await _client.SendAsync(beforeRequest, TestContext.Current.CancellationToken);
        before.StatusCode.Should().Be(HttpStatusCode.OK);
        using var beforeBody = JsonDocument.Parse(await before.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        beforeBody.RootElement.GetProperty("result").GetProperty("sessionId").GetGuid().Should().Be(sessionId);
        beforeBody.RootElement.GetProperty("result").GetProperty("expiresAt").GetDateTime().Should().Be(deadline.UtcDateTime);

        _factory.Time.UtcNow = deadline;
        using var expiredRequest = SessionRequest(HttpMethod.Get, token);
        using var expired = await _client.SendAsync(expiredRequest, TestContext.Current.CancellationToken);
        expired.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Each_validation_reads_the_current_role_and_displayed_name_without_changing_the_session()
    {
        var token = await SignInAsync();
        using var firstRequest = SessionRequest(HttpMethod.Get, token);
        using var first = await _client.SendAsync(firstRequest, TestContext.Current.CancellationToken);
        using var firstBody = JsonDocument.Parse(await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var original = firstBody.RootElement.GetProperty("result");
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
            var account = await db.Accounts.SingleAsync(TestContext.Current.CancellationToken);
            db.Entry(account).Property(existing => existing.Role).CurrentValue = AccountRole.Manager;
            db.Entry(account).ComplexProperty(existing => existing.Name).CurrentValue = Name.Create("Мария", "Петрова").Value;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var request = SessionRequest(HttpMethod.Get, token);
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var current = body.RootElement.GetProperty("result");
        current.GetProperty("sessionId").GetGuid().Should().Be(original.GetProperty("sessionId").GetGuid());
        current.GetProperty("accountId").GetGuid().Should().Be(original.GetProperty("accountId").GetGuid());
        current.GetProperty("expiresAt").GetDateTime().Should().Be(original.GetProperty("expiresAt").GetDateTime());
        current.GetProperty("role").GetString().Should().Be("Manager");
        current.GetProperty("firstName").GetString().Should().Be("Мария");
        current.GetProperty("lastName").GetString().Should().Be("Петрова");
    }

    [Fact]
    public async Task A_deleted_Account_cannot_use_an_existing_session()
    {
        var token = await SignInAsync();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
            var account = await db.Accounts.SingleAsync(TestContext.Current.CancellationToken);
            db.Entry(account).Property(existing => existing.State).CurrentValue = AccountState.Deleted;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var request = SessionRequest(HttpMethod.Get, token);
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Session_validation_is_outside_the_login_and_registration_limits()
    {
        var token = await SignInAsync();
        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var rejected = await _client.PostAsJsonAsync("/login", new { }, TestContext.Current.CancellationToken);
        }
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var rejected = await _client.PostAsJsonAsync("/register", new { }, TestContext.Current.CancellationToken);
        }

        for (var attempt = 0; attempt < 11; attempt++)
        {
            using var request = SessionRequest(HttpMethod.Get, token);
            using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Database_unavailability_returns_a_temporary_error_and_preserves_the_session()
    {
        var token = await SignInAsync();
        await _factory.PauseDatabaseAsync();
        try
        {
            using var request = SessionRequest(HttpMethod.Get, token);
            using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
            response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            response.Headers.WwwAuthenticate.Should().BeEmpty();
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            body.RootElement.GetProperty("error").GetProperty("type").GetString().Should().Be("ServiceUnavailable");
        }
        finally
        {
            await _factory.ResumeDatabaseAsync();
        }

        using var recoveredRequest = SessionRequest(HttpMethod.Get, token);
        using var recovered = await _client.SendAsync(recoveredRequest, TestContext.Current.CancellationToken);
        recovered.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<string> SignInAsync(bool register = true)
    {
        if (register)
        {
            using var registration = await _client.PostAsJsonAsync("/register",
                new RegisterAccountRequest("Анна", "Иванова", "chef01", "Secret1!", "Secret1!"),
                TestContext.Current.CancellationToken);
            registration.StatusCode.Should().Be(HttpStatusCode.Created);
        }

        using var login = await _client.PostAsJsonAsync("/login", new LoginRequest("chef01", "Secret1!"),
            TestContext.Current.CancellationToken);
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await login.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("result").GetProperty("token").GetString()!;
    }

    private static HttpRequestMessage SessionRequest(HttpMethod method, string token)
    {
        var request = new HttpRequestMessage(method, "/session");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return request;
    }
}
