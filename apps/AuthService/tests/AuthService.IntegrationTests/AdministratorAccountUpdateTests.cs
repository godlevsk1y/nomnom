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
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AuthService.IntegrationTests;

public sealed class AdministratorAccountUpdateTests : IClassFixture<AuthServiceTestWebFactory>, IAsyncLifetime
{
    private const string Password = "Secret1!";
    private readonly AuthServiceTestWebFactory _factory;
    private readonly HttpClient _client;
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public AdministratorAccountUpdateTests(AuthServiceTestWebFactory factory)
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
    public async Task Administrator_can_replace_an_Account_and_its_Profile()
    {
        await SignInAsAdministratorAsync();
        var target = await SeedAccountAsync("target01", AccountRole.Administrator);

        using var response = await _client.PutAsJsonAsync($"/accounts/{target}", new
        {
            FirstName = " Анна ", LastName = " Иванова ", Login = "  RENAMED01  ", Role = "Manager",
            Patronymic = "Сергеевна", BirthDate = "1990-04-15", PhoneNumber = "123456", Address = "Москва",
        }, Cancellation);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await ReadResultAsync(response);
        updated.GetProperty("id").GetGuid().Should().Be(target);
        updated.GetProperty("login").GetString().Should().Be("renamed01");
        updated.GetProperty("firstName").GetString().Should().Be("Анна");
        updated.GetProperty("lastName").GetString().Should().Be("Иванова");
        updated.GetProperty("role").GetString().Should().Be("Manager");
        updated.GetProperty("state").GetString().Should().Be("Active");
        updated.GetProperty("patronymic").GetString().Should().Be("Сергеевна");
        updated.GetProperty("birthDate").GetString().Should().Be("1990-04-15");
        updated.GetProperty("phoneNumber").GetString().Should().Be("123456");
        updated.GetProperty("address").GetString().Should().Be("Москва");
        updated.EnumerateObject().Should().HaveCount(10);

        using var detail = await _client.GetAsync($"/accounts/{target}", Cancellation);
        detail.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonElement.DeepEquals(await ReadResultAsync(detail), updated).Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Omitted_or_null_Profile_values_clear_all_optional_fields(bool sendNulls)
    {
        await SignInAsAdministratorAsync();
        var target = await SeedAccountAsync("target01", AccountRole.Chef);
        var request = ValidUpdate();
        request["Patronymic"] = "Сергеевна";
        request["BirthDate"] = "1990-04-15";
        request["PhoneNumber"] = "123456";
        request["Address"] = "Москва";
        using var initial = await _client.PutAsJsonAsync($"/accounts/{target}", request, Cancellation);
        initial.StatusCode.Should().Be(HttpStatusCode.OK);

        var replacement = ValidUpdate("  RENAMED01  ");
        if (sendNulls)
        {
            foreach (var field in new[] { "Patronymic", "BirthDate", "PhoneNumber", "Address" })
            {
                replacement[field] = null;
            }
        }

        using var response = await _client.PutAsJsonAsync($"/accounts/{target}", replacement, Cancellation);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await ReadResultAsync(response);
        updated.GetProperty("login").GetString().Should().Be("renamed01");
        foreach (var field in new[] { "patronymic", "birthDate", "phoneNumber", "address" })
        {
            updated.GetProperty(field).ValueKind.Should().Be(JsonValueKind.Null);
        }

        using var detail = await _client.GetAsync($"/accounts/{target}", Cancellation);
        JsonElement.DeepEquals(await ReadResultAsync(detail), updated).Should().BeTrue();
    }

    [Theory]
    [InlineData("FirstName", null)]
    [InlineData("LastName", " ")]
    [InlineData("Login", "bad/login")]
    [InlineData("Role", null)]
    [InlineData("Role", "2")]
    [InlineData("Role", "administrator")]
    [InlineData("Address", "bad\0address")]
    public async Task Invalid_updates_leave_Account_details_unchanged(string field, string? value)
    {
        await SignInAsAdministratorAsync();
        var target = await SeedAccountAsync("target01", AccountRole.Chef);
        using var before = await _client.GetAsync($"/accounts/{target}", Cancellation);
        var request = ValidUpdate(role: "Manager");
        request[field] = value;

        using var response = await _client.PutAsJsonAsync($"/accounts/{target}", request, Cancellation);

        var messages = await AssertErrorAsync(response, HttpStatusCode.BadRequest, "Validation");
        messages.EnumerateArray().Should().Contain(message => message.GetProperty("invalidField").GetString() == field);
        using var after = await _client.GetAsync($"/accounts/{target}", Cancellation);
        JsonElement.DeepEquals(await ReadResultAsync(before), await ReadResultAsync(after)).Should().BeTrue();
    }

    [Fact]
    public async Task Rename_preserves_sessions_and_password_and_releases_the_previous_login()
    {
        await SignInAsAdministratorAsync();
        var target = await SeedAccountAsync("target01", AccountRole.Chef);
        using var owner = await OpenSessionAsync("target01");
        using var secondDevice = await OpenSessionAsync("target01");
        using var before = await owner.GetAsync("/session", Cancellation);
        using var secondBefore = await secondDevice.GetAsync("/session", Cancellation);
        var session = await ReadResultAsync(before);
        var secondSession = await ReadResultAsync(secondBefore);
        _factory.Time.UtcNow = _factory.Time.UtcNow.AddHours(2);
        var request = ValidUpdate(role: "Administrator");
        request["Password"] = "Changed1!";

        using var rename = await _client.PutAsJsonAsync($"/accounts/{target}", request, Cancellation);
        rename.StatusCode.Should().Be(HttpStatusCode.OK);

        using var after = await owner.GetAsync("/session", Cancellation);
        after.StatusCode.Should().Be(HttpStatusCode.OK);
        var current = await ReadResultAsync(after);
        current.GetProperty("sessionId").GetGuid().Should().Be(session.GetProperty("sessionId").GetGuid());
        current.GetProperty("expiresAt").GetDateTime().Should().Be(session.GetProperty("expiresAt").GetDateTime());
        current.GetProperty("accountId").GetGuid().Should().Be(target);
        current.GetProperty("login").GetString().Should().Be("renamed01");
        current.GetProperty("role").GetString().Should().Be("Administrator");
        using var secondAfter = await secondDevice.GetAsync("/session", Cancellation);
        secondAfter.StatusCode.Should().Be(HttpStatusCode.OK);
        var secondCurrent = await ReadResultAsync(secondAfter);
        secondCurrent.GetProperty("sessionId").GetGuid().Should().Be(secondSession.GetProperty("sessionId").GetGuid());
        secondCurrent.GetProperty("expiresAt").GetDateTime().Should().Be(secondSession.GetProperty("expiresAt").GetDateTime());
        using var access = await owner.GetAsync($"/accounts/{target}", Cancellation);
        access.StatusCode.Should().Be(HttpStatusCode.OK);

        using var oldLogin = await owner.PostAsJsonAsync("/login", new LoginRequest("target01", Password), Cancellation);
        oldLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var newLogin = await owner.PostAsJsonAsync("/login", new LoginRequest("RENAMED01", Password), Cancellation);
        newLogin.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadResultAsync(newLogin)).GetProperty("account").GetProperty("id").GetGuid().Should().Be(target);

        using var reuse = await _client.PostAsJsonAsync("/accounts", CreateTargetRequest(), Cancellation);
        reuse.StatusCode.Should().Be(HttpStatusCode.Created);
        (await ReadResultAsync(reuse)).GetProperty("id").GetGuid().Should().NotBe(target);
    }

    [Fact]
    public async Task Missing_and_deleted_Accounts_cannot_be_updated()
    {
        await SignInAsAdministratorAsync();
        var deletedId = await SeedAccountAsync("target01", AccountRole.Chef);
        await SetAccountStateAsync(deletedId, AccountState.Deleted);

        using var missing = await _client.PutAsJsonAsync($"/accounts/{Guid.NewGuid()}", ValidUpdate(), Cancellation);
        using var deleted = await _client.PutAsJsonAsync($"/accounts/{deletedId}", ValidUpdate(), Cancellation);

        var missingError = await AssertErrorAsync(missing, HttpStatusCode.NotFound, "NotFound");
        var deletedError = await AssertErrorAsync(deleted, HttpStatusCode.NotFound, "NotFound");
        JsonElement.DeepEquals(missingError, deletedError).Should().BeTrue();
        deletedError[0].GetProperty("code").GetString().Should().Be("account.not_found");
        using var retained = await _client.PostAsJsonAsync("/accounts", CreateTargetRequest(), Cancellation);
        retained.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task The_last_active_Administrator_cannot_be_demoted_even_with_a_deleted_Administrator()
    {
        var administrator = await SignInAsAdministratorAsync();
        var deleted = await SeedAccountAsync("deleted01", AccountRole.Administrator);
        await SetAccountStateAsync(deleted, AccountState.Deleted);

        using var before = await _client.GetAsync($"/accounts/{administrator}", Cancellation);
        using var sessionBefore = await _client.GetAsync("/session", Cancellation);
        using var response = await _client.PutAsJsonAsync($"/accounts/{administrator}", ValidUpdate(), Cancellation);

        var messages = await AssertErrorAsync(response, HttpStatusCode.Conflict, "Conflict");
        messages[0].GetProperty("code").GetString().Should().Be("account.administrator.last_active");
        using var after = await _client.GetAsync($"/accounts/{administrator}", Cancellation);
        JsonElement.DeepEquals(await ReadResultAsync(before), await ReadResultAsync(after)).Should().BeTrue();
        using var sessionAfter = await _client.GetAsync("/session", Cancellation);
        JsonElement.DeepEquals(await ReadResultAsync(sessionBefore), await ReadResultAsync(sessionAfter)).Should().BeTrue();
    }

    [Fact]
    public async Task Concurrent_self_demotions_leave_one_Administrator_and_preserve_both_sessions()
    {
        var first = await SignInAsAdministratorAsync();
        var second = await SeedAccountAsync("admin02", AccountRole.Administrator);
        using var secondClient = await OpenSessionAsync("admin02");

        var responses = await Task.WhenAll(
            _client.PutAsJsonAsync($"/accounts/{first}", ValidUpdate("admin01"), Cancellation),
            secondClient.PutAsJsonAsync($"/accounts/{second}", ValidUpdate("admin02"), Cancellation));
        using var firstResult = responses[0];
        using var secondResult = responses[1];

        responses.Select(response => response.StatusCode).Should()
            .BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        var conflict = responses.Single(response => response.StatusCode == HttpStatusCode.Conflict);
        var messages = await AssertErrorAsync(conflict, HttpStatusCode.Conflict, "Conflict");
        messages[0].GetProperty("code").GetString().Should().Be("account.administrator.last_active");

        var demoted = firstResult.IsSuccessStatusCode ? _client : secondClient;
        var remaining = firstResult.IsSuccessStatusCode ? secondClient : _client;
        using var demotedSession = await demoted.GetAsync("/session", Cancellation);
        demotedSession.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadResultAsync(demotedSession)).GetProperty("role").GetString().Should().Be("Chef");
        using var remainingSession = await remaining.GetAsync("/session", Cancellation);
        (await ReadResultAsync(remainingSession)).GetProperty("role").GetString().Should().Be("Administrator");
        using var forbidden = await demoted.GetAsync("/accounts", Cancellation);
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var allowed = await remaining.GetAsync("/accounts", Cancellation);
        allowed.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("create")]
    [InlineData("register")]
    [InlineData("rename")]
    public async Task Concurrent_Account_writes_allow_only_one_owner_of_a_normalized_login(string competingOperation)
    {
        await SignInAsAdministratorAsync();
        var target = await SeedAccountAsync("original01", AccountRole.Chef);
        var other = await SeedAccountAsync("original02", AccountRole.Chef);
        using var secondClient = _factory.CreateRegistrationClient();
        secondClient.DefaultRequestHeaders.Authorization = _client.DefaultRequestHeaders.Authorization;

        var competitor = competingOperation switch
        {
            "create" => secondClient.PostAsJsonAsync("/accounts", CreateTargetRequest(), Cancellation),
            "register" => secondClient.PostAsJsonAsync("/register",
                new RegisterAccountRequest("Анна", "Иванова", "target01", Password, Password), Cancellation),
            _ => secondClient.PutAsJsonAsync($"/accounts/{other}", ValidUpdate("target01"), Cancellation),
        };
        var responses = await Task.WhenAll(
            _client.PutAsJsonAsync($"/accounts/{target}", ValidUpdate("  TARGET01  "), Cancellation),
            competitor);
        using var updated = responses[0];
        using var competing = responses[1];
        var conflict = responses.Should().ContainSingle(response => response.StatusCode == HttpStatusCode.Conflict).Subject;
        var success = responses.Should().ContainSingle(response => response.IsSuccessStatusCode).Subject;
        var messages = await AssertErrorAsync(conflict, HttpStatusCode.Conflict, "Conflict");
        messages[0].GetProperty("code").GetString().Should().Be("account.login.unavailable");
        var owner = (await ReadResultAsync(success)).GetProperty("id").GetGuid();

        using var signIn = await secondClient.PostAsJsonAsync("/login", new LoginRequest("target01", Password), Cancellation);
        signIn.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadResultAsync(signIn)).GetProperty("account").GetProperty("id").GetGuid().Should().Be(owner);
        if (updated.StatusCode == HttpStatusCode.Conflict)
        {
            using var unchanged = await _client.GetAsync($"/accounts/{target}", Cancellation);
            var details = await ReadResultAsync(unchanged);
            details.GetProperty("login").GetString().Should().Be("original01");
            details.GetProperty("firstName").GetString().Should().Be("Иван");
        }
    }

    [Fact]
    public async Task Concurrent_updates_to_one_Account_replace_all_editable_details()
    {
        await SignInAsAdministratorAsync();
        var target = await SeedAccountAsync("target01", AccountRole.Chef);
        var first = ValidUpdate("first01", "Manager");
        first["Address"] = "Москва";
        var second = ValidUpdate("second01", "Chef");
        second["FirstName"] = "Мария";
        second["PhoneNumber"] = "123456";

        var responses = await Task.WhenAll(
            _client.PutAsJsonAsync($"/accounts/{target}", first, Cancellation),
            _client.PutAsJsonAsync($"/accounts/{target}", second, Cancellation));
        using var firstResponse = responses[0];
        using var secondResponse = responses[1];
        firstResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        secondResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var firstSaved = await ReadResultAsync(firstResponse);
        firstSaved.GetProperty("address").GetString().Should().Be("Москва");
        firstSaved.GetProperty("phoneNumber").ValueKind.Should().Be(JsonValueKind.Null);
        var secondSaved = await ReadResultAsync(secondResponse);
        secondSaved.GetProperty("address").ValueKind.Should().Be(JsonValueKind.Null);
        secondSaved.GetProperty("phoneNumber").GetString().Should().Be("123456");

        using var detail = await _client.GetAsync($"/accounts/{target}", Cancellation);
        var current = await ReadResultAsync(detail);
        (JsonElement.DeepEquals(current, firstSaved) || JsonElement.DeepEquals(current, secondSaved)).Should().BeTrue();
    }

    [Fact]
    public async Task Failed_commit_preserves_Account_details_login_and_sessions()
    {
        await SignInAsAdministratorAsync();
        var target = await SeedAccountAsync("target01", AccountRole.Chef);
        using var owner = await OpenSessionAsync("target01");
        using var detailBefore = await _client.GetAsync($"/accounts/{target}", Cancellation);
        using var sessionBefore = await owner.GetAsync("/session", Cancellation);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION reject_account_update() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'Simulated storage failure' USING ERRCODE = '53300'; END;
            $$;
            CREATE CONSTRAINT TRIGGER reject_account_update AFTER UPDATE ON accounts
            DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION reject_account_update();
            """, Cancellation);
        try
        {
            var request = ValidUpdate(role: "Manager");
            request["Address"] = "Москва";
            using var response = await _client.PutAsJsonAsync($"/accounts/{target}", request, Cancellation);
            var messages = await AssertErrorAsync(response, HttpStatusCode.ServiceUnavailable, "ServiceUnavailable");
            messages[0].GetProperty("code").GetString().Should().Be("account.persistence.unavailable");
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("""
                DROP TRIGGER reject_account_update ON accounts;
                DROP FUNCTION reject_account_update();
                """, Cancellation);
        }

        using var detailAfter = await _client.GetAsync($"/accounts/{target}", Cancellation);
        JsonElement.DeepEquals(await ReadResultAsync(detailBefore), await ReadResultAsync(detailAfter)).Should().BeTrue();
        using var sessionAfter = await owner.GetAsync("/session", Cancellation);
        JsonElement.DeepEquals(await ReadResultAsync(sessionBefore), await ReadResultAsync(sessionAfter)).Should().BeTrue();
        using var oldLogin = await owner.PostAsJsonAsync("/login", new LoginRequest("target01", Password), Cancellation);
        oldLogin.StatusCode.Should().Be(HttpStatusCode.OK);
        using var newLogin = await owner.PostAsJsonAsync("/login", new LoginRequest("renamed01", Password), Cancellation);
        newLogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var reuse = await _client.PostAsJsonAsync("/accounts", CreateTargetRequest(), Cancellation);
        reuse.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Profile_migration_preserves_existing_Accounts_and_sessions()
    {
        await SignInAsAdministratorAsync();
        var target = await SeedAccountAsync("target01", AccountRole.Manager);
        using var owner = await OpenSessionAsync("target01");
        using var before = await owner.GetAsync("/session", Cancellation);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261120064336_CreateSessions", Cancellation);
        await migrator.MigrateAsync(cancellationToken: Cancellation);

        using var after = await owner.GetAsync("/session", Cancellation);
        after.StatusCode.Should().Be(HttpStatusCode.OK);
        JsonElement.DeepEquals(await ReadResultAsync(before), await ReadResultAsync(after)).Should().BeTrue();
        using var login = await owner.PostAsJsonAsync("/login", new LoginRequest("target01", Password), Cancellation);
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadResultAsync(login)).GetProperty("account").GetProperty("id").GetGuid().Should().Be(target);
        using var update = await _client.PutAsJsonAsync($"/accounts/{target}", ValidUpdate(), Cancellation);
        update.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<HttpClient> OpenSessionAsync(string login)
    {
        var token = await SignInAsync(login);
        var client = _factory.CreateRegistrationClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static CreateAccountRequest CreateTargetRequest() =>
        new("Анна", "Иванова", "  TARGET01  ", Password, Password);

    private static Dictionary<string, string?> ValidUpdate(string login = "renamed01", string role = "Chef") => new()
    {
        ["FirstName"] = "Анна",
        ["LastName"] = "Иванова",
        ["Login"] = login,
        ["Role"] = role,
    };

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

    private static async Task<JsonElement> ReadResultAsync(HttpResponseMessage response)
    {
        var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        envelope.GetProperty("isError").GetBoolean().Should().BeFalse();
        envelope.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null);
        return envelope.GetProperty("result");
    }
}
