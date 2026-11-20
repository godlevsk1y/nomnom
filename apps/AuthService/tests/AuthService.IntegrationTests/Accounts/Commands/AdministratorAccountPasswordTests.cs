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
using Npgsql;
using Serilog.Formatting.Json;
using Xunit;

namespace AuthService.IntegrationTests.Accounts.Commands;

public sealed class AdministratorAccountPasswordTests : IClassFixture<AuthServiceTestWebFactory>, IAsyncLifetime
{
    private const string Password = "Secret1!";
    private const string NewPassword = "Changed2@";
    private readonly AuthServiceTestWebFactory _factory;
    private readonly HttpClient _client;
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public AdministratorAccountPasswordTests(AuthServiceTestWebFactory factory)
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
    public async Task Administrator_can_replace_another_Administrators_password_and_revoke_all_target_sessions()
    {
        await SeedAccountAsync("admin01", AccountRole.Administrator);
        var target = await SeedAccountAsync("admin02", AccountRole.Administrator);
        using var actor = await OpenSessionAsync("admin01");
        using var actorSecond = await OpenSessionAsync("admin01");
        using var owner = await OpenSessionAsync("admin02");
        using var ownerSecond = await OpenSessionAsync("admin02");
        var actorSession = await ReadSessionAsync(actor);
        var actorSecondSession = await ReadSessionAsync(actorSecond);
        _factory.Time.UtcNow = _factory.Time.UtcNow.AddHours(2);

        using var response = await ReplacePasswordAsync(actor, target);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var acknowledgement = await ReadResultAsync(response);
        acknowledgement.EnumerateObject().Should().ContainSingle();
        acknowledgement.GetProperty("passwordReplaced").GetBoolean().Should().BeTrue();
        await AssertSessionStatusAsync(owner, HttpStatusCode.Unauthorized);
        await AssertSessionStatusAsync(ownerSecond, HttpStatusCode.Unauthorized);
        JsonElement.DeepEquals(await ReadSessionAsync(actor), actorSession).Should().BeTrue();
        JsonElement.DeepEquals(await ReadSessionAsync(actorSecond), actorSecondSession).Should().BeTrue();
        await AssertPasswordChangedAsync("admin02");
        await AssertCredentialsAreAbsentFromLogsAsync(target);
    }

    [Fact]
    public async Task Replacing_own_password_ends_the_acting_session_and_other_sessions()
    {
        var administrator = await SeedAccountAsync("admin01", AccountRole.Administrator);
        using var actor = await OpenSessionAsync("admin01");
        using var second = await OpenSessionAsync("admin01");

        using var response = await ReplacePasswordAsync(actor, administrator);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        await AssertSessionStatusAsync(actor, HttpStatusCode.Unauthorized);
        await AssertSessionStatusAsync(second, HttpStatusCode.Unauthorized);
        await AssertPasswordChangedAsync("admin01");
    }

    [Theory]
    [InlineData(null, NewPassword, "Password")]
    [InlineData("weak", "weak", "Password")]
    [InlineData(NewPassword, null, "PasswordConfirmation")]
    [InlineData(NewPassword, Password, "PasswordConfirmation")]
    public async Task Invalid_password_requests_preserve_credentials_and_sessions(
        string? password, string? confirmation, string field)
    {
        await SeedAccountAsync("admin01", AccountRole.Administrator);
        var target = await SeedAccountAsync("target01", AccountRole.Chef);
        using var actor = await OpenSessionAsync("admin01");
        using var owner = await OpenSessionAsync("target01");
        var session = await ReadSessionAsync(owner);

        using var response = await actor.PutAsJsonAsync($"/accounts/{target}/password",
            new { Password = password, PasswordConfirmation = confirmation }, Cancellation);

        var messages = await AssertErrorAsync(response, HttpStatusCode.BadRequest, "Validation");
        messages.EnumerateArray().Should().Contain(message => message.GetProperty("invalidField").GetString() == field);
        JsonElement.DeepEquals(await ReadSessionAsync(owner), session).Should().BeTrue();
        await AssertPasswordUnchangedAsync("target01");
    }

    [Fact]
    public async Task Missing_and_deleted_Accounts_return_the_same_error()
    {
        await SeedAccountAsync("admin01", AccountRole.Administrator);
        var deletedId = await SeedAccountAsync("deleted01", AccountRole.Chef);
        using var actor = await OpenSessionAsync("admin01");
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        await db.Accounts.Where(account => account.Id == deletedId)
            .ExecuteUpdateAsync(update => update.SetProperty(account => account.State, AccountState.Deleted), Cancellation);

        using var missing = await ReplacePasswordAsync(actor, Guid.NewGuid());
        using var deleted = await ReplacePasswordAsync(actor, deletedId);

        var missingError = await AssertErrorAsync(missing, HttpStatusCode.NotFound, "NotFound");
        var deletedError = await AssertErrorAsync(deleted, HttpStatusCode.NotFound, "NotFound");
        JsonElement.DeepEquals(missingError, deletedError).Should().BeTrue();
        deletedError[0].GetProperty("code").GetString().Should().Be("account.not_found");
    }

    [Fact]
    public async Task Failed_commit_preserves_the_password_and_every_session()
    {
        await SeedAccountAsync("admin01", AccountRole.Administrator);
        var target = await SeedAccountAsync("target01", AccountRole.Chef);
        using var actor = await OpenSessionAsync("admin01");
        using var owner = await OpenSessionAsync("target01");
        using var ownerSecond = await OpenSessionAsync("target01");
        var session = await ReadSessionAsync(owner);
        var secondSession = await ReadSessionAsync(ownerSecond);
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION reject_password_replacement() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'Simulated storage failure' USING ERRCODE = '53300'; END;
            $$;
            CREATE CONSTRAINT TRIGGER reject_password_replacement AFTER UPDATE OF password_hash ON accounts
            DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION reject_password_replacement();
            """, Cancellation);
        try
        {
            using var response = await ReplacePasswordAsync(actor, target);
            var messages = await AssertErrorAsync(response, HttpStatusCode.ServiceUnavailable, "ServiceUnavailable");
            messages[0].GetProperty("code").GetString().Should().Be("account.persistence.unavailable");
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("""
                DROP TRIGGER reject_password_replacement ON accounts;
                DROP FUNCTION reject_password_replacement();
                """, Cancellation);
        }

        JsonElement.DeepEquals(await ReadSessionAsync(owner), session).Should().BeTrue();
        JsonElement.DeepEquals(await ReadSessionAsync(ownerSecond), secondSession).Should().BeTrue();
        await AssertPasswordUnchangedAsync("target01");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Concurrent_sign_in_with_the_previous_password_leaves_no_valid_session(bool signInFirst)
    {
        await SeedAccountAsync("admin01", AccountRole.Administrator);
        var target = await SeedAccountAsync("target01", AccountRole.Chef);
        using var actor = await OpenSessionAsync("admin01");
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        await using var observer = new NpgsqlConnection(db.Database.GetConnectionString());
        await observer.OpenAsync(Cancellation);
        await using var gate = await db.Database.BeginTransactionAsync(Cancellation);
        await db.Database.ExecuteSqlAsync($"SELECT id FROM accounts WHERE id = {target} FOR UPDATE", Cancellation);

        // Queue both HTTP requests behind the held row lock in the desired order.
        using var waitBudget = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        waitBudget.CancelAfter(TimeSpan.FromSeconds(2));
        var first = signInFirst ? SignInAsync("target01", Password) : ReplacePasswordAsync(actor, target);
        await WaitForAccountLockWaitersAsync(observer, 1, waitBudget.Token);
        var second = signInFirst ? ReplacePasswordAsync(actor, target) : SignInAsync("target01", Password);
        await WaitForAccountLockWaitersAsync(observer, 2, waitBudget.Token);
        await gate.CommitAsync(Cancellation);

        using var signIn = await (signInFirst ? first : second);
        using var reset = await (signInFirst ? second : first);
        reset.StatusCode.Should().Be(HttpStatusCode.OK);
        signIn.StatusCode.Should().Be(signInFirst ? HttpStatusCode.OK : HttpStatusCode.Unauthorized);
        if (signInFirst)
        {
            var token = (await ReadResultAsync(signIn)).GetProperty("token").GetString();
            using var owner = _factory.CreateRegistrationClient();
            owner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            await AssertSessionStatusAsync(owner, HttpStatusCode.Unauthorized);
        }

        await AssertPasswordChangedAsync("target01");
    }

    private static async Task WaitForAccountLockWaitersAsync(
        NpgsqlConnection connection, int count, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand("""
            SELECT count(*) FROM pg_stat_activity
            WHERE datname = current_database() AND cardinality(pg_blocking_pids(pid)) > 0
            """, connection);
        while ((long)(await command.ExecuteScalarAsync(cancellationToken))! < count)
        {
            await Task.Delay(10, cancellationToken);
        }
    }

    private async Task AssertPasswordUnchangedAsync(string login)
    {
        using var oldSignIn = await SignInAsync(login, Password);
        oldSignIn.StatusCode.Should().Be(HttpStatusCode.OK);
        using var newSignIn = await SignInAsync(login, NewPassword);
        newSignIn.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private async Task AssertCredentialsAreAbsentFromLogsAsync(Guid target)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        var hash = await db.Accounts.Where(account => account.Id == target)
            .Select(account => account.PasswordHash).SingleAsync(Cancellation);
        using var logs = new StringWriter(CultureInfo.InvariantCulture);
        var formatter = new JsonFormatter(renderMessage: true);
        foreach (var logEvent in _factory.LogEvents)
        {
            formatter.Format(logEvent, logs);
        }

        var output = logs.ToString();
        output.Should().Contain("signed in");
        (output.Contains(NewPassword, StringComparison.Ordinal) || output.Contains(hash, StringComparison.Ordinal))
            .Should().BeFalse("application logs must not contain the new password or its hash");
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

    private Task<HttpResponseMessage> ReplacePasswordAsync(HttpClient actor, Guid accountId) =>
        actor.PutAsJsonAsync($"/accounts/{accountId}/password",
            new { Password = NewPassword, PasswordConfirmation = NewPassword }, Cancellation);

    private async Task AssertPasswordChangedAsync(string login)
    {
        using var oldSignIn = await SignInAsync(login, Password);
        oldSignIn.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var newSignIn = await SignInAsync(login, NewPassword);
        newSignIn.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<HttpClient> OpenSessionAsync(string login)
    {
        using var response = await SignInAsync(login, Password);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var token = (await ReadResultAsync(response)).GetProperty("token").GetString();
        var client = _factory.CreateRegistrationClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private Task<HttpResponseMessage> SignInAsync(string login, string password) =>
        _client.PostAsJsonAsync("/login", new LoginRequest(login, password), Cancellation);

    private static async Task<JsonElement> ReadSessionAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/session", Cancellation);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await ReadResultAsync(response);
    }

    private static async Task AssertSessionStatusAsync(HttpClient client, HttpStatusCode status)
    {
        using var response = await client.GetAsync("/session", Cancellation);
        response.StatusCode.Should().Be(status);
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

    private static async Task<JsonElement> ReadResultAsync(HttpResponseMessage response)
    {
        var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        envelope.GetProperty("isError").GetBoolean().Should().BeFalse();
        envelope.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null);
        return envelope.GetProperty("result");
    }
}
