using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AuthService.Contracts.Accounts;
using AuthService.Domain.Models;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Postgres;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Formatting.Json;
using Xunit;

namespace AuthService.IntegrationTests.Accounts.Commands;

public sealed class AdministratorAccountTests : IClassFixture<AuthServiceTestWebFactory>, IAsyncLifetime
{
    private const string Password = "Secret1!";
    private readonly AuthServiceTestWebFactory _factory;
    private readonly HttpClient _client;
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public AdministratorAccountTests(AuthServiceTestWebFactory factory)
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
    public async Task Administrator_can_create_and_read_the_same_Account()
    {
        await SignInAsAdministratorAsync();
        var request = new
        {
            FirstName = " Анна ", LastName = " Иванова ", Login = "  Chef01  ",
            Password, PasswordConfirmation = Password,
        };

        using var response = await _client.PostAsJsonAsync("/accounts", request, Cancellation);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var created = await ReadAccountAsync(response);
        created.GetProperty("id").GetGuid().Should().NotBeEmpty();
        created.GetProperty("login").GetString().Should().Be("chef01");
        created.GetProperty("firstName").GetString().Should().Be("Анна");
        created.GetProperty("lastName").GetString().Should().Be("Иванова");
        created.GetProperty("role").GetString().Should().Be("Chef");
        created.GetProperty("state").GetString().Should().Be("Active");

        var accountId = created.GetProperty("id").GetGuid();
        response.Headers.Location.Should().Be(new Uri($"/accounts/{accountId}", UriKind.Relative));
        using var detail = await _client.GetAsync(response.Headers.Location, Cancellation);
        detail.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonElement.DeepEquals(await ReadAccountAsync(detail), created).Should().BeTrue();
    }

    [Fact]
    public async Task Created_Account_can_sign_in_and_creation_issues_no_session()
    {
        var administrator = await SignInAsAdministratorAsync();

        using var response = await _client.PostAsJsonAsync("/accounts", ValidRequest(), Cancellation);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Headers.Should().NotContainKey("Set-Cookie");
        var accountId = (await ReadAccountAsync(response)).GetProperty("id").GetGuid();

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        (await db.Sessions.AnyAsync(session => session.AccountId == accountId, Cancellation)).Should().BeFalse();

        var account = await db.Accounts.SingleAsync(account => account.Id == accountId, Cancellation);
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Account>>();
        hasher.VerifyHashedPassword(account, account.PasswordHash, Password).Should().Be(PasswordVerificationResult.Success);
        var session = await db.Sessions.SingleAsync(session => session.AccountId == administrator, Cancellation);
        AssertSecretsAreAbsentFromLogs(account.PasswordHash, session.TokenHash);

        using var login = await _client.PostAsJsonAsync("/login", new LoginRequest("target01", Password), Cancellation);
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadResultAsync(login)).GetProperty("account").GetProperty("id").GetGuid().Should().Be(accountId);
    }

    [Theory]
    [InlineData("Chef")]
    [InlineData("Manager")]
    [InlineData("Administrator")]
    public async Task Administrator_can_assign_each_role(string role)
    {
        await SignInAsAdministratorAsync();
        var request = ValidRequest();
        request["Role"] = role;

        using var response = await _client.PostAsJsonAsync("/accounts", request, Cancellation);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var account = await ReadAccountAsync(response);
        account.GetProperty("role").GetString().Should().Be(role);
    }

    [Theory]
    [InlineData("FirstName", null)]
    [InlineData("FirstName", "Анна\0")]
    [InlineData("LastName", " ")]
    [InlineData("Login", "chef/01")]
    [InlineData("Password", "secret1!")]
    [InlineData("PasswordConfirmation", "Secret2!")]
    [InlineData("Role", null)]
    [InlineData("Role", "administrator")]
    [InlineData("Role", "2")]
    public async Task Invalid_creation_returns_a_field_error_and_creates_no_Account(string field, string? value)
    {
        await SignInAsAdministratorAsync();
        var request = ValidRequest();
        request[field] = value;

        using var response = await _client.PostAsJsonAsync("/accounts", request, Cancellation);

        var messages = await AssertErrorAsync(response, HttpStatusCode.BadRequest, "Validation");
        messages.EnumerateArray().Should().Contain(message => message.GetProperty("invalidField").GetString() == field);
        await AssertTargetDoesNotExistAsync();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Bearer malformed")]
    [InlineData("Bearer aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Administrative_operations_reject_missing_malformed_and_unknown_sessions(string? authorization)
    {
        var target = await SeedAccountAsync("viewed01", AccountRole.Chef);
        if (authorization is not null)
        {
            _client.DefaultRequestHeaders.Add("Authorization", authorization);
        }

        await AssertAccessDeniedAsync(target, HttpStatusCode.Unauthorized, "Unauthorized", "session.invalid");
    }

    [Theory]
    [InlineData("Expired")]
    [InlineData("Revoked")]
    [InlineData("Deleted")]
    public async Task Administrative_operations_reject_sessions_that_have_ended(string reason)
    {
        var administrator = await SignInAsAdministratorAsync();
        var target = await SeedAccountAsync("viewed01", AccountRole.Chef);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        switch (reason)
        {
            case "Expired":
                _factory.Time.UtcNow = _factory.Time.UtcNow.AddHours(720);
                break;
            case "Revoked":
                await db.Sessions.Where(session => session.AccountId == administrator).ExecuteDeleteAsync(Cancellation);
                break;
            case "Deleted":
                await SetAccountStateAsync(administrator, AccountState.Deleted);
                break;
        }

        await AssertAccessDeniedAsync(target, HttpStatusCode.Unauthorized, "Unauthorized", "session.invalid");
    }

    [Theory]
    [InlineData(AccountRole.Chef)]
    [InlineData(AccountRole.Manager)]
    public async Task Administrative_operations_use_the_current_Account_role(AccountRole currentRole)
    {
        var administrator = await SignInAsAdministratorAsync();
        var target = await SeedAccountAsync("viewed01", AccountRole.Chef);
        using var owner = _factory.CreateRegistrationClient();
        owner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await SignInAsync("viewed01"));
        using var sessionBefore = await owner.GetAsync("/session", Cancellation);
        sessionBefore.StatusCode.Should().Be(HttpStatusCode.OK);
        using var before = await _client.GetAsync($"/accounts/{target}", Cancellation);
        before.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        await db.Accounts.Where(account => account.Id == administrator)
            .ExecuteUpdateAsync(updates => updates.SetProperty(account => account.Role, currentRole), Cancellation);

        await AssertAccessDeniedAsync(target, HttpStatusCode.Forbidden, "Forbidden", "session.forbidden");

        using var sessionAfter = await owner.GetAsync("/session", Cancellation);
        sessionAfter.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonElement.DeepEquals(await ReadResultAsync(sessionBefore), await ReadResultAsync(sessionAfter)).Should().BeTrue();
        using var signIn = await owner.PostAsJsonAsync("/login", new LoginRequest("viewed01", Password), Cancellation);
        signIn.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Missing_and_deleted_Accounts_return_the_same_not_found_error()
    {
        await SignInAsAdministratorAsync();
        var deletedAccount = await SeedAccountAsync("deleted01", AccountRole.Administrator);
        await SetAccountStateAsync(deletedAccount, AccountState.Deleted);

        using var missing = await _client.GetAsync($"/accounts/{Guid.NewGuid()}", Cancellation);
        using var deleted = await _client.GetAsync($"/accounts/{deletedAccount}", Cancellation);

        var missingMessages = await AssertErrorAsync(missing, HttpStatusCode.NotFound, "NotFound");
        var deletedMessages = await AssertErrorAsync(deleted, HttpStatusCode.NotFound, "NotFound");
        JsonElement.DeepEquals(missingMessages, deletedMessages).Should().BeTrue();
        deletedMessages[0].GetProperty("code").GetString().Should().Be("account.not_found");
    }

    [Fact]
    public async Task A_retained_deleted_Account_keeps_its_login_reserved()
    {
        await SignInAsAdministratorAsync();
        var deletedAccount = await SeedAccountAsync("target01", AccountRole.Chef);
        await SetAccountStateAsync(deletedAccount, AccountState.Deleted);

        using var response = await _client.PostAsJsonAsync("/accounts", ValidRequest(), Cancellation);

        var messages = await AssertErrorAsync(response, HttpStatusCode.Conflict, "Conflict");
        messages[0].GetProperty("code").GetString().Should().Be("account.login.unavailable");
    }

    [Fact]
    public async Task Concurrent_creation_and_registration_allow_only_one_Account_per_normalized_login()
    {
        await SignInAsAdministratorAsync();
        using var publicClient = _factory.CreateRegistrationClient();
        var registration = new RegisterAccountRequest("Анна", "Иванова", "target01", Password, Password);

        var responses = await Task.WhenAll(
            _client.PostAsJsonAsync("/accounts", ValidRequest(), Cancellation),
            publicClient.PostAsJsonAsync("/register", registration, Cancellation));

        using var creationResponse = responses[0];
        using var registrationResponse = responses[1];
        responses.Select(response => response.StatusCode).Should()
            .BeEquivalentTo([HttpStatusCode.Created, HttpStatusCode.Conflict]);
        var conflict = responses.Single(response => response.StatusCode == HttpStatusCode.Conflict);
        var messages = await AssertErrorAsync(conflict, HttpStatusCode.Conflict, "Conflict");
        messages[0].GetProperty("code").GetString().Should().Be("account.login.unavailable");

        using var login = await publicClient.PostAsJsonAsync("/login", new LoginRequest("TARGET01", Password), Cancellation);
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        var winner = await ReadResultAsync(responses.Single(response => response.StatusCode == HttpStatusCode.Created));
        (await ReadResultAsync(login)).GetProperty("account").GetProperty("id").GetGuid()
            .Should().Be(winner.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task A_failed_commit_rolls_back_creation_and_allows_a_retry()
    {
        await SignInAsAdministratorAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION reject_account_insert() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'Simulated storage failure' USING ERRCODE = '53300'; END;
            $$;
            CREATE CONSTRAINT TRIGGER reject_account_insert AFTER INSERT ON accounts
            DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION reject_account_insert();
            """, Cancellation);
        try
        {
            using var response = await _client.PostAsJsonAsync("/accounts", ValidRequest(), Cancellation);
            var messages = await AssertErrorAsync(response, HttpStatusCode.ServiceUnavailable, "ServiceUnavailable");
            messages[0].GetProperty("code").GetString().Should().Be("account.persistence.unavailable");
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("""
                DROP TRIGGER reject_account_insert ON accounts;
                DROP FUNCTION reject_account_insert();
                """, Cancellation);
        }

        await AssertTargetDoesNotExistAsync();
        using var retry = await _client.PostAsJsonAsync("/accounts", ValidRequest(), Cancellation);
        retry.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Administrative_operations_reject_requests_while_PostgreSQL_is_unavailable()
    {
        var administrator = await SignInAsAdministratorAsync();
        await _factory.PauseDatabaseAsync();
        try
        {
            var responses = await Task.WhenAll(
                _client.PostAsJsonAsync("/accounts", ValidRequest(), Cancellation),
                _client.GetAsync($"/accounts/{administrator}", Cancellation),
                _client.GetAsync("/accounts", Cancellation),
                _client.PutAsJsonAsync($"/accounts/{administrator}", ValidUpdateRequest(), Cancellation),
                _client.PutAsJsonAsync($"/accounts/{administrator}/password", ValidPasswordRequest(), Cancellation),
                _client.DeleteAsync($"/accounts/{administrator}", Cancellation));
            using var creation = responses[0];
            using var detail = responses[1];
            using var list = responses[2];
            using var update = responses[3];
            using var password = responses[4];
            using var deletion = responses[5];
            foreach (var response in responses)
            {
                var messages = await AssertErrorAsync(response, HttpStatusCode.ServiceUnavailable, "ServiceUnavailable");
                messages[0].GetProperty("code").GetString().Should().Be("session.unavailable");
            }
        }
        finally
        {
            await _factory.ResumeDatabaseAsync();
        }

        await AssertTargetDoesNotExistAsync();
        using var recovered = await _client.GetAsync($"/accounts/{administrator}", Cancellation);
        recovered.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<Guid> SignInAsAdministratorAsync()
    {
        var id = await SeedAccountAsync("admin01", AccountRole.Administrator);
        var token = await SignInAsync("admin01");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return id;
    }

    private async Task SetAccountStateAsync(Guid id, AccountState state)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        await db.Accounts.Where(account => account.Id == id)
            .ExecuteUpdateAsync(updates => updates.SetProperty(account => account.State, state), Cancellation);
    }

    private async Task AssertAccessDeniedAsync(Guid target, HttpStatusCode status, string errorType, string code)
    {
        using var creation = await _client.PostAsJsonAsync("/accounts", ValidRequest(), Cancellation);
        using var detail = await _client.GetAsync($"/accounts/{target}", Cancellation);
        using var list = await _client.GetAsync("/accounts", Cancellation);
        using var update = await _client.PutAsJsonAsync($"/accounts/{target}", ValidUpdateRequest(), Cancellation);
        using var password = await _client.PutAsJsonAsync($"/accounts/{target}/password", ValidPasswordRequest(), Cancellation);
        foreach (var response in new[] { creation, detail, list, update, password })
        {
            var messages = await AssertErrorAsync(response, status, errorType);
            messages[0].GetProperty("code").GetString().Should().Be(code);
            if (status == HttpStatusCode.Unauthorized)
            {
                response.Headers.WwwAuthenticate.Should().ContainSingle(header => header.Scheme == "Bearer");
            }
        }

        await AssertTargetDoesNotExistAsync();
    }

    private async Task AssertTargetDoesNotExistAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        (await db.Accounts.AnyAsync(account => account.Login.Value == "target01", Cancellation)).Should().BeFalse();
    }

    private void AssertSecretsAreAbsentFromLogs(string passwordHash, byte[] tokenHash)
    {
        using var logs = new StringWriter(CultureInfo.InvariantCulture);
        var formatter = new JsonFormatter(renderMessage: true);
        foreach (var logEvent in _factory.LogEvents)
        {
            formatter.Format(logEvent, logs);
        }

        var output = logs.ToString();
        output.Should().Contain("created by an Administrator");
        (output.Contains(Password, StringComparison.Ordinal) ||
            output.Contains(passwordHash, StringComparison.Ordinal) ||
            output.Contains(_client.DefaultRequestHeaders.Authorization!.Parameter!, StringComparison.Ordinal) ||
            output.Contains(Convert.ToBase64String(tokenHash), StringComparison.Ordinal) ||
            output.Contains(Convert.ToHexString(tokenHash), StringComparison.OrdinalIgnoreCase))
            .Should().BeFalse("application logs must not contain credential material");
    }

    private static ReplaceAccountPasswordRequest ValidPasswordRequest() =>
        new("Changed2@", "Changed2@");

    private static UpdateAccountRequest ValidUpdateRequest() =>
        new("Анна", "Иванова", "renamed01", "Chef");

    private static Dictionary<string, string?> ValidRequest() => new()
    {
        ["FirstName"] = "Анна",
        ["LastName"] = "Иванова",
        ["Login"] = "  TARGET01  ",
        ["Password"] = Password,
        ["PasswordConfirmation"] = Password,
    };

    private static async Task<JsonElement> AssertErrorAsync(
        HttpResponseMessage response, HttpStatusCode status, string errorType)
    {
        response.StatusCode.Should().Be(status);
        var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        envelope.GetProperty("isError").GetBoolean().Should().BeTrue();
        envelope.GetProperty("result").ValueKind.Should().Be(JsonValueKind.Null);
        var error = envelope.GetProperty("error");
        error.GetProperty("type").GetString().Should().Be(errorType);
        return error.GetProperty("messages");
    }

    private async Task<Guid> SeedAccountAsync(string login, AccountRole role)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var account = Account.Create(Login.Create(login).Value, Name.Create("Иван", "Петров").Value, role);
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Account>>();
        account.SetPasswordHash(hasher.HashPassword(account, Password));

        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        db.Accounts.Add(account);
        await db.SaveChangesAsync(Cancellation);
        return account.Id;
    }

    private async Task<string> SignInAsync(string login)
    {
        using var response = await _client.PostAsJsonAsync("/login", new LoginRequest(login, Password), Cancellation);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await ReadResultAsync(response)).GetProperty("token").GetString()!;
    }

    private static async Task<JsonElement> ReadAccountAsync(HttpResponseMessage response)
    {
        var result = await ReadResultAsync(response);
        result.EnumerateObject().Select(property => property.Name).Should()
            .BeEquivalentTo(["id", "login", "firstName", "lastName", "role", "state"]);
        return result;
    }

    private static async Task<JsonElement> ReadResultAsync(HttpResponseMessage response)
    {
        var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        envelope.GetProperty("isError").GetBoolean().Should().BeFalse();
        envelope.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null);
        return envelope.GetProperty("result");
    }
}
