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
using Npgsql;
using Xunit;

namespace AuthService.IntegrationTests.Accounts.Commands;

public sealed class AdministratorAccountDeletionTests : IClassFixture<AuthServiceTestWebFactory>, IAsyncLifetime
{
    private const string Password = "Secret1!";
    private readonly AuthServiceTestWebFactory _factory;
    private readonly HttpClient _client;
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public AdministratorAccountDeletionTests(AuthServiceTestWebFactory factory)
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

    [Theory]
    [InlineData(AccountRole.Administrator)]
    [InlineData(AccountRole.Chef)]
    [InlineData(AccountRole.Manager)]
    public async Task Deletion_revokes_target_sessions_and_hides_the_Account(AccountRole role)
    {
        var administrator = await SeedAccountAsync("admin01", AccountRole.Administrator);
        var target = await SeedAccountAsync("target01", role);
        using var actor = await OpenSessionAsync("admin01");
        using var owner = await OpenSessionAsync("target01");
        using var ownerSecond = await OpenSessionAsync("target01");

        using var response = await actor.DeleteAsync($"/accounts/{target}", Cancellation);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await response.Content.ReadAsByteArrayAsync(Cancellation)).Should().BeEmpty();
        await AssertSessionStatusAsync(owner, HttpStatusCode.Unauthorized);
        await AssertSessionStatusAsync(ownerSecond, HttpStatusCode.Unauthorized);
        await AssertSessionStatusAsync(actor, HttpStatusCode.OK);
        using var signIn = await SignInAsync("target01", Password);
        signIn.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var list = await actor.GetAsync("/accounts", Cancellation);
        list.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await ReadResultAsync(list);
        page.GetProperty("totalCount").GetInt64().Should().Be(1);
        page.GetProperty("items")[0].GetProperty("id").GetGuid().Should().Be(administrator);

        using var details = await actor.GetAsync($"/accounts/{target}", Cancellation);
        using var update = await UpdateAsync(actor, target, AccountRole.Chef);
        using var replacement = await ReplacePasswordAsync(actor, target);
        using var repeat = await actor.DeleteAsync($"/accounts/{target}", Cancellation);
        using var missing = await actor.DeleteAsync($"/accounts/{Guid.NewGuid()}", Cancellation);
        foreach (var rejected in new[] { details, update, replacement, repeat, missing })
        {
            await AssertErrorAsync(rejected, HttpStatusCode.NotFound, "account.not_found");
        }
    }

    [Fact]
    public async Task Deletion_preserves_the_original_retention_start_Profile_credentials_and_login()
    {
        var administrator = await SeedAccountAsync("admin01", AccountRole.Administrator);
        var target = await SeedAccountAsync("target01", AccountRole.Chef);
        using var actor = await OpenSessionAsync("admin01");
        var original = await ReadStoredAccountAsync(target);
        _factory.Time.UtcNow = new DateTimeOffset(2026, 11, 20, 16, 30, 0, TimeSpan.FromHours(3));

        using var deleted = await actor.DeleteAsync($"/accounts/{target}", Cancellation);
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        _factory.Time.UtcNow = _factory.Time.UtcNow.AddHours(335);

        using var repeat = await actor.DeleteAsync($"/accounts/{target}", Cancellation);
        await AssertErrorAsync(repeat, HttpStatusCode.NotFound, "account.not_found");

        var registration = new RegisterAccountRequest("Анна", "Иванова", " TARGET01 ", Password, Password, "Chef");
        using var register = await _client.PostAsJsonAsync("/register", registration, Cancellation);
        await AssertErrorAsync(register, HttpStatusCode.Conflict, "account.login.unavailable");
        using var create = await actor.PostAsJsonAsync("/accounts", registration, Cancellation);
        await AssertErrorAsync(create, HttpStatusCode.Conflict, "account.login.unavailable");
        using var rename = await actor.PutAsJsonAsync($"/accounts/{administrator}",
            new { Login = "TARGET01", FirstName = "Иван", LastName = "Петров", Role = "Administrator" }, Cancellation);
        await AssertErrorAsync(rename, HttpStatusCode.Conflict, "account.login.unavailable");

        var retained = await ReadStoredAccountAsync(target);
        retained.Should().BeEquivalentTo(original, options => options
            .Excluding(account => account.State).Excluding(account => account.DeletedAt));
        retained.State.Should().Be(AccountState.Deleted);
        retained.DeletedAt.Should().Be(new DateTime(2026, 11, 20, 13, 30, 0, DateTimeKind.Utc));
        retained.DeletedAt!.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task Migration_preserves_active_Accounts_and_leaves_legacy_deletion_times_unknown()
    {
        var active = await SeedAccountAsync("admin01", AccountRole.Administrator);
        var legacy = await SeedAccountAsync("legacy01", AccountRole.Chef);
        using var actor = await OpenSessionAsync("admin01");
        var original = await ReadStoredAccountAsync(active);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261120064336_CreateSessions", Cancellation);
        try
        {
            await db.Database.ExecuteSqlAsync($"UPDATE accounts SET state = 'Deleted' WHERE id = {legacy}", Cancellation);
        }
        finally
        {
            await migrator.MigrateAsync(cancellationToken: Cancellation);
        }

        (await ReadStoredAccountAsync(active)).Should().BeEquivalentTo(original);
        var retained = await ReadStoredAccountAsync(legacy);
        retained.State.Should().Be(AccountState.Deleted);
        retained.DeletedAt.Should().BeNull();
        using var repeat = await actor.DeleteAsync($"/accounts/{legacy}", Cancellation);
        await AssertErrorAsync(repeat, HttpStatusCode.NotFound, "account.not_found");
        (await ReadStoredAccountAsync(legacy)).DeletedAt.Should().BeNull();
        await AssertSessionStatusAsync(actor, HttpStatusCode.OK);
        using var signIn = await SignInAsync("admin01", Password);
        signIn.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Self_deletion_requires_another_active_Administrator()
    {
        var administrator = await SeedAccountAsync("admin01", AccountRole.Administrator);
        using var actor = await OpenSessionAsync("admin01");
        using var second = await OpenSessionAsync("admin01");

        using var rejected = await actor.DeleteAsync($"/accounts/{administrator}", Cancellation);
        await AssertErrorAsync(rejected, HttpStatusCode.Conflict, "account.administrator.last_active");
        (await ReadStoredAccountAsync(administrator)).DeletedAt.Should().BeNull();
        await AssertSessionStatusAsync(actor, HttpStatusCode.OK);
        await AssertSessionStatusAsync(second, HttpStatusCode.OK);

        await SeedAccountAsync("admin02", AccountRole.Administrator);
        using var deleted = await actor.DeleteAsync($"/accounts/{administrator}", Cancellation);
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        await AssertSessionStatusAsync(actor, HttpStatusCode.Unauthorized);
        await AssertSessionStatusAsync(second, HttpStatusCode.Unauthorized);
        using var subsequent = await actor.GetAsync("/accounts", Cancellation);
        await AssertErrorAsync(subsequent, HttpStatusCode.Unauthorized, "session.invalid");
    }

    [Theory]
    [InlineData(AccountRole.Chef)]
    [InlineData(AccountRole.Manager)]
    public async Task Deletion_requires_an_Administrator_session(AccountRole role)
    {
        var target = await SeedAccountAsync("admin01", AccountRole.Administrator);
        await SeedAccountAsync("actor01", role);
        using var actor = await OpenSessionAsync("actor01");
        using var anonymous = await _client.DeleteAsync($"/accounts/{target}", Cancellation);
        await AssertErrorAsync(anonymous, HttpStatusCode.Unauthorized, "session.invalid");

        using var forbidden = await actor.DeleteAsync($"/accounts/{target}", Cancellation);
        await AssertErrorAsync(forbidden, HttpStatusCode.Forbidden, "session.forbidden");
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid");
        using var invalid = await _client.DeleteAsync($"/accounts/{target}", Cancellation);
        await AssertErrorAsync(invalid, HttpStatusCode.Unauthorized, "session.invalid");
    }

    [Fact]
    public async Task Failed_commit_rolls_back_deletion_timestamp_and_session_revocation()
    {
        await SeedAccountAsync("admin01", AccountRole.Administrator);
        var target = await SeedAccountAsync("target01", AccountRole.Chef);
        using var actor = await OpenSessionAsync("admin01");
        using var owner = await OpenSessionAsync("target01");
        using var ownerSecond = await OpenSessionAsync("target01");
        var original = await ReadStoredAccountAsync(target);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION reject_account_deletion() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'Simulated storage failure' USING ERRCODE = '53300'; END;
            $$;
            CREATE CONSTRAINT TRIGGER reject_account_deletion AFTER UPDATE OF deleted_at ON accounts
            DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION reject_account_deletion();
            """, Cancellation);
        try
        {
            using var response = await actor.DeleteAsync($"/accounts/{target}", Cancellation);
            await AssertErrorAsync(response, HttpStatusCode.ServiceUnavailable, "account.persistence.unavailable");
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("""
                DROP TRIGGER reject_account_deletion ON accounts;
                DROP FUNCTION reject_account_deletion();
                """, Cancellation);
        }

        (await ReadStoredAccountAsync(target)).Should().BeEquivalentTo(original);
        await AssertSessionStatusAsync(owner, HttpStatusCode.OK);
        await AssertSessionStatusAsync(ownerSecond, HttpStatusCode.OK);
        using var retry = await actor.DeleteAsync($"/accounts/{target}", Cancellation);
        retry.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Concurrent_removals_preserve_one_active_Administrator(bool deleteFirst, bool deleteSecond)
    {
        var firstId = await SeedAccountAsync("admin01", AccountRole.Administrator);
        var secondId = await SeedAccountAsync("admin02", AccountRole.Administrator);
        using var firstActor = await OpenSessionAsync("admin01");
        using var secondActor = await OpenSessionAsync("admin02");

        var (first, second) = await RaceOnAccountAsync(firstId,
            () => RemoveAdministratorAsync(firstActor, firstId, deleteFirst),
            () => RemoveAdministratorAsync(secondActor, secondId, deleteSecond));
        using (first)
        using (second)
        {
            first.StatusCode.Should().Be(deleteFirst ? HttpStatusCode.NoContent : HttpStatusCode.OK);
            await AssertErrorAsync(second, HttpStatusCode.Conflict, "account.administrator.last_active");
        }

        await AssertSessionStatusAsync(secondActor, HttpStatusCode.OK);
        using var list = await secondActor.GetAsync("/accounts?role=Administrator", Cancellation);
        list.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await ReadResultAsync(list);
        page.GetProperty("totalCount").GetInt64().Should().Be(1);
        page.GetProperty("items")[0].GetProperty("id").GetGuid().Should().Be(secondId);
    }

    public enum AccountOperation
    {
        SignIn,
        ReplacePassword,
        Update,
    }

    [Theory]
    [InlineData(AccountOperation.SignIn, true)]
    [InlineData(AccountOperation.SignIn, false)]
    [InlineData(AccountOperation.ReplacePassword, true)]
    [InlineData(AccountOperation.ReplacePassword, false)]
    [InlineData(AccountOperation.Update, true)]
    [InlineData(AccountOperation.Update, false)]
    public async Task Concurrent_mutations_follow_the_Account_lock_order(AccountOperation operation, bool mutationFirst)
    {
        await SeedAccountAsync("admin01", AccountRole.Administrator);
        var target = await SeedAccountAsync("target01", AccountRole.Chef);
        using var actor = await OpenSessionAsync("admin01");
        using var owner = await OpenSessionAsync("target01");
        var original = await ReadStoredAccountAsync(target);

        Task<HttpResponseMessage> DeleteAsync() => actor.DeleteAsync($"/accounts/{target}", Cancellation);
        Task<HttpResponseMessage> MutateAsync() => operation switch
        {
            AccountOperation.SignIn => SignInAsync("target01", Password),
            AccountOperation.ReplacePassword => ReplacePasswordAsync(actor, target),
            AccountOperation.Update => UpdateAsync(actor, target, AccountRole.Manager),
            _ => throw new ArgumentOutOfRangeException(nameof(operation)),
        };

        var (first, second) = mutationFirst
            ? await RaceOnAccountAsync(target, MutateAsync, DeleteAsync)
            : await RaceOnAccountAsync(target, DeleteAsync, MutateAsync);
        using var deletion = mutationFirst ? second : first;
        using var mutation = mutationFirst ? first : second;
        deletion.StatusCode.Should().Be(HttpStatusCode.NoContent);
        if (mutationFirst)
        {
            mutation.StatusCode.Should().Be(HttpStatusCode.OK);
            if (operation == AccountOperation.SignIn)
            {
                using var newOwner = _factory.CreateRegistrationClient();
                var token = (await ReadResultAsync(mutation)).GetProperty("token").GetString();
                newOwner.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
                await AssertSessionStatusAsync(newOwner, HttpStatusCode.Unauthorized);
            }
        }
        else if (operation == AccountOperation.SignIn)
        {
            await AssertErrorAsync(mutation, HttpStatusCode.Unauthorized, "account.credentials.invalid");
        }
        else
        {
            await AssertErrorAsync(mutation, HttpStatusCode.NotFound, "account.not_found");
        }

        await AssertSessionStatusAsync(owner, HttpStatusCode.Unauthorized);
        var stored = await ReadStoredAccountAsync(target);
        stored.State.Should().Be(AccountState.Deleted);
        stored.Role.Should().Be(mutationFirst && operation == AccountOperation.Update ? AccountRole.Manager : original.Role);
        stored.Login.Value.Should().Be(mutationFirst && operation == AccountOperation.Update ? "renamed01" : original.Login.Value);
        if (mutationFirst && operation == AccountOperation.ReplacePassword)
        {
            stored.PasswordHash.Should().NotBe(original.PasswordHash);
        }
        else
        {
            stored.PasswordHash.Should().Be(original.PasswordHash);
        }

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        (await db.Sessions.AnyAsync(session => session.AccountId == target, Cancellation)).Should().BeFalse();
    }

    private async Task<(HttpResponseMessage First, HttpResponseMessage Second)> RaceOnAccountAsync(
        Guid accountId, Func<Task<HttpResponseMessage>> first, Func<Task<HttpResponseMessage>> second)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        await using var observer = new NpgsqlConnection(db.Database.GetConnectionString());
        await observer.OpenAsync(Cancellation);
        await using var gate = await db.Database.BeginTransactionAsync(Cancellation);
        await db.Database.ExecuteSqlAsync($"SELECT id FROM accounts WHERE id = {accountId} FOR UPDATE", Cancellation);

        using var waitBudget = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        waitBudget.CancelAfter(TimeSpan.FromSeconds(2));
        var firstResponse = first();
        await WaitForAccountLockWaitersAsync(observer, 1, waitBudget.Token);
        var secondResponse = second();
        await WaitForAccountLockWaitersAsync(observer, 2, waitBudget.Token);
        await gate.CommitAsync(Cancellation);

        return (await firstResponse, await secondResponse);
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

    private static Task<HttpResponseMessage> RemoveAdministratorAsync(HttpClient actor, Guid accountId, bool delete) =>
        delete ? actor.DeleteAsync($"/accounts/{accountId}", Cancellation)
            : UpdateAsync(actor, accountId, AccountRole.Chef);

    private async Task<Account> ReadStoredAccountAsync(Guid accountId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        return await db.Accounts.SingleAsync(account => account.Id == accountId, Cancellation);
    }

    private static Task<HttpResponseMessage> UpdateAsync(HttpClient actor, Guid accountId, AccountRole role) =>
        actor.PutAsJsonAsync($"/accounts/{accountId}",
            new { Login = "renamed01", FirstName = "Пётр", LastName = "Иванов", Role = role.ToString() }, Cancellation);

    private static Task<HttpResponseMessage> ReplacePasswordAsync(HttpClient actor, Guid accountId) =>
        actor.PutAsJsonAsync($"/accounts/{accountId}/password",
            new { Password = "Changed2@", PasswordConfirmation = "Changed2@" }, Cancellation);

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.Should().Be(status);
        var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        envelope.GetProperty("isError").GetBoolean().Should().BeTrue();
        envelope.GetProperty("result").ValueKind.Should().Be(JsonValueKind.Null);
        envelope.GetProperty("error").GetProperty("messages")[0].GetProperty("code").GetString().Should().Be(code);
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
