using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AuthService.Contracts.Accounts;
using AuthService.Contracts.Communication;
using AuthService.Contracts.Communication.Http;
using AuthService.Domain.Models;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Postgres;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Xunit;

namespace AuthService.IntegrationTests.Accounts.Commands;

public sealed class LoginTests : IClassFixture<AuthServiceTestWebFactory>, IAsyncLifetime
{
    private readonly AuthServiceTestWebFactory _factory;
    private readonly HttpClient _client;

    public LoginTests(AuthServiceTestWebFactory factory)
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
    public async Task Valid_credentials_return_a_token_and_the_current_Account_with_a_fixed_deadline()
    {
        var accountId = await SeedAccountAsync();


        using var response = await _client.PostAsJsonAsync("/login",
            new { Login = "  cHeF01  ", Password = "Secret1!" }, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("isError").GetBoolean().Should().BeFalse();
        var result = body.RootElement.GetProperty("result");
        result.GetProperty("token").GetString().Should().MatchRegex("^[A-Za-z0-9_-]{43}$");
        var expiresAt = result.GetProperty("expiresAt").GetDateTime();
        expiresAt.Should().Be(new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc));
        expiresAt.Kind.Should().Be(DateTimeKind.Utc);
        var account = result.GetProperty("account");
        account.GetProperty("id").GetGuid().Should().Be(accountId);
        account.GetProperty("login").GetString().Should().Be("chef01");
        account.GetProperty("firstName").GetString().Should().Be("Анна");
        account.GetProperty("lastName").GetString().Should().Be("Иванова");
        account.GetProperty("role").GetString().Should().Be("Chef");
        var json = body.RootElement.GetRawText();
        json.Should().NotContain("Secret1!").And.NotContain("passwordHash").And.NotContain("tokenHash");
        response.Headers.Should().NotContainKey("Set-Cookie");
    }

    [Fact]
    public async Task The_eleventh_login_request_is_limited_independently_of_registration_and_other_IPs()
    {
        await SeedAccountAsync();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var registration = await _client.PostAsJsonAsync("/register", new { }, TestContext.Current.CancellationToken);
            registration.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        for (var attempt = 0; attempt < 10; attempt++)
        {
            using var accepted = await _client.PostAsJsonAsync("/login", new { }, TestContext.Current.CancellationToken);
            accepted.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using var response = await _client.PostAsJsonAsync("/login",
            new { Login = "Chef01", Password = "Secret1!" }, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter!.Delta.Should().BeGreaterThan(TimeSpan.Zero).And.BeLessThanOrEqualTo(TimeSpan.FromMinutes(1));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("error").GetProperty("type").GetString().Should().Be("TooManyRequests");
        body.RootElement.GetProperty("error").GetProperty("messages")[0].GetProperty("code").GetString()
            .Should().Be("account.login.rate_limit");
        using var otherClient = _factory.CreateRegistrationClient();
        using var otherResponse = await otherClient.PostAsJsonAsync("/login",
            new { Login = "Chef01", Password = "Secret1!" }, TestContext.Current.CancellationToken);
        otherResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        using var registrationLimited = await _client.PostAsJsonAsync("/register", new { }, TestContext.Current.CancellationToken);
        registrationLimited.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        using var registrationBody = JsonDocument.Parse(await registrationLimited.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        registrationBody.RootElement.GetProperty("error").GetProperty("messages")[0].GetProperty("code").GetString()
            .Should().Be("account.registration.rate_limit");
    }

    [Theory]
    [InlineData("unknown", "Secret1!", AccountState.Active)]
    [InlineData("Chef01", "Wrong1!", AccountState.Active)]
    [InlineData("Chef01", "Secret1! ", AccountState.Active)]
    [InlineData("Chef01", "Secret1!", AccountState.Deleted)]
    public async Task Incorrect_credentials_and_deleted_Accounts_return_the_same_public_error(
        string login, string password, AccountState state)
    {
        await SeedAccountAsync(state);

        using var response = await _client.PostAsJsonAsync("/login",
            new { Login = login, Password = password }, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.Should().ContainSingle(header => header.Scheme == "Bearer");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("isError").GetBoolean().Should().BeTrue();
        var error = body.RootElement.GetProperty("error");
        error.GetProperty("type").GetString().Should().Be("Unauthorized");
        var messages = error.GetProperty("messages").EnumerateArray().ToArray();
        messages.Should().ContainSingle();
        messages[0].GetProperty("code").GetString().Should().Be("account.credentials.invalid");
        messages[0].GetProperty("message").GetString().Should().Be("Неверный логин или пароль");
        body.RootElement.GetRawText().Should().NotContain("token").And.NotContain("passwordHash");
    }

    [Fact]
    public async Task Typed_login_returns_the_current_Account_and_preserves_credential_errors()
    {
        await SeedAccountAsync(role: AccountRole.Administrator);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{nameof(AuthServiceOptions)}:{nameof(AuthServiceOptions.BaseAddress)}"] = "http://localhost/",
            [$"{nameof(AuthServiceOptions)}:{nameof(AuthServiceOptions.Timeout)}"] = "00:00:10",
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthService(configuration);
        services.AddHttpClient(nameof(IAuthServiceCommunication), client =>
            client.DefaultRequestHeaders.Add("X-Test-Client-IP", "198.51.100.2"))
            .ConfigurePrimaryHttpMessageHandler(() => _factory.Server.CreateHandler());
        await using var provider = services.BuildServiceProvider();
        var communication = provider.GetRequiredService<IAuthServiceCommunication>();

        var signedIn = await communication.LoginAccountAsync(new LoginRequest("  CHEF01  ", "Secret1!"),
            TestContext.Current.CancellationToken);

        signedIn.IsSuccess.Should().BeTrue();
        signedIn.Value.Token.Should().MatchRegex("^[A-Za-z0-9_-]{43}$");
        signedIn.Value.Account.Login.Should().Be("chef01");
        signedIn.Value.Account.Role.Should().Be("Administrator");
        var rejected = await communication.LoginAccountAsync(new LoginRequest("chef01", "Wrong1!"),
            TestContext.Current.CancellationToken);
        rejected.IsFailure.Should().BeTrue();
        rejected.Error.Messages.Should().ContainSingle(message => message.Code == "account.credentials.invalid");
    }

    [Theory]
    [InlineData("Login", null)]
    [InlineData("Login", "")]
    [InlineData("Login", "   ")]
    [InlineData("Login", "abcd")]
    [InlineData("Login", "шеф01")]
    [InlineData("Password", null)]
    [InlineData("Password", "")]
    [InlineData("Password", "   ")]
    [InlineData("Password", "A1!ab")]
    [InlineData("Password", "secret1!")]
    [InlineData("Password", "Secret!!")]
    [InlineData("Password", "Secret12")]
    [InlineData("Password", "Secret1&")]
    public async Task Invalid_input_returns_field_errors(string field, string? value)
    {
        var request = new Dictionary<string, string?> { ["Login"] = "Chef01", ["Password"] = "Secret1!" };
        request[field] = value;

        using var response = await _client.PostAsJsonAsync("/login", request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("error").GetProperty("type").GetString().Should().Be("Validation");
        body.RootElement.GetProperty("error").GetProperty("messages").EnumerateArray()
            .Should().Contain(message => message.GetProperty("invalidField").GetString() == field);
        if (field == "Password")
        {
            body.RootElement.GetProperty("error").GetProperty("messages").EnumerateArray()
                .Should().Contain(message => message.GetProperty("code").GetString() == "account.password.invalid");
        }
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("{\"password\":5}")]
    public async Task Malformed_requests_return_validation_Envelopes(string json)
    {
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

        using var response = await _client.PostAsync("/login", content, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("error").GetProperty("type").GetString().Should().Be("Validation");
    }

    [Fact]
    public async Task Concurrent_logins_return_independent_tokens()
    {
        await SeedAccountAsync();
        var responses = await Task.WhenAll(
            _client.PostAsJsonAsync("/login", new LoginRequest("chef01", "Secret1!"), TestContext.Current.CancellationToken),
            _client.PostAsJsonAsync("/login", new LoginRequest("chef01", "Secret1!"), TestContext.Current.CancellationToken));
        try
        {
            var tokens = new List<string>();
            foreach (var response in responses)
            {
                response.StatusCode.Should().Be(HttpStatusCode.OK);
                using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
                tokens.Add(body.RootElement.GetProperty("result").GetProperty("token").GetString()!);
            }

            tokens.Should().OnlyHaveUniqueItems();
        }
        finally
        {
            foreach (var response in responses) response.Dispose();
        }
    }

    [Fact]
    public async Task Login_returns_the_current_role_after_an_operator_changes_it()
    {
        var accountId = await SeedAccountAsync();
        using var first = await _client.PostAsJsonAsync("/login", new LoginRequest("chef01", "Secret1!"),
            TestContext.Current.CancellationToken);
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
            var account = await db.Accounts.SingleAsync(account => account.Id == accountId, TestContext.Current.CancellationToken);
            db.Entry(account).Property(existing => existing.Role).CurrentValue = AccountRole.Manager;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        using var response = await _client.PostAsJsonAsync("/login", new LoginRequest("chef01", "Secret1!"),
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("result").GetProperty("account").GetProperty("role").GetString().Should().Be("Manager");
    }

    [Fact]
    public async Task Login_verifies_older_password_hashes_after_password_validation()
    {
        await SeedAccountAsync(hasher: new PasswordHasher<Account>(Options.Create(
            new PasswordHasherOptions { IterationCount = 10_000 })));

        using var response = await _client.PostAsJsonAsync("/login", new LoginRequest("chef01", "Secret1!"),
            TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("result").GetProperty("token").GetString().Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Failed_session_persistence_returns_an_error_without_a_token(bool failOnCommit)
    {
        await SeedAccountAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION reject_session_insert() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'Simulated storage failure' USING ERRCODE = '53300'; END;
            $$;
            """, TestContext.Current.CancellationToken);
        var triggerSql = failOnCommit
            ? """
              CREATE CONSTRAINT TRIGGER reject_session_insert AFTER INSERT ON sessions
              DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION reject_session_insert();
              """
            : """
              CREATE TRIGGER reject_session_insert BEFORE INSERT ON sessions
              FOR EACH ROW EXECUTE FUNCTION reject_session_insert();
              """;
        await db.Database.ExecuteSqlRawAsync(triggerSql, TestContext.Current.CancellationToken);
        try
        {
            using var response = await _client.PostAsJsonAsync("/login", new LoginRequest("chef01", "Secret1!"),
                TestContext.Current.CancellationToken);

            response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            body.RootElement.GetProperty("error").GetProperty("type").GetString().Should().Be("ServiceUnavailable");
            body.RootElement.GetRawText().Should().NotContain("token").And.NotContain("Secret1!");
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER reject_session_insert ON sessions; DROP FUNCTION reject_session_insert();",
                TestContext.Current.CancellationToken);
        }

        using var recovered = await _client.PostAsJsonAsync("/login", new LoginRequest("chef01", "Secret1!"),
            TestContext.Current.CancellationToken);
        recovered.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<Guid> SeedAccountAsync(AccountState state = AccountState.Active, AccountRole role = AccountRole.Chef,
        string password = "Secret1!", IPasswordHasher<Account>? hasher = null)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        var account = Account.Create(Login.Create("Chef01").Value,
            Name.Create("Анна", "Иванова").Value, role);
        account.SetPasswordHash((hasher ?? scope.ServiceProvider.GetRequiredService<IPasswordHasher<Account>>())
            .HashPassword(account, password));
        db.Accounts.Add(account);
        db.Entry(account).Property(existing => existing.State).CurrentValue = state;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return account.Id;
    }
}
