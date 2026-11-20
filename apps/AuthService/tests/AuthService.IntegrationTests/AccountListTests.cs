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
using Xunit;

namespace AuthService.IntegrationTests;

public sealed class AccountListTests : IClassFixture<AuthServiceTestWebFactory>, IAsyncLifetime
{
    private const string Password = "Secret1!";
    private readonly AuthServiceTestWebFactory _factory;
    private readonly HttpClient _client;
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    public AccountListTests(AuthServiceTestWebFactory factory)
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
    public async Task Administrator_can_list_Accounts_with_default_pagination_and_safe_fields()
    {
        var id = await SignInAsync();

        var page = await ReadPageAsync("/accounts");

        page.GetProperty("page").GetInt32().Should().Be(1);
        page.GetProperty("pageSize").GetInt32().Should().Be(20);
        page.GetProperty("totalCount").GetInt64().Should().Be(1);
        var account = page.GetProperty("items").EnumerateArray().Should().ContainSingle().Subject;
        account.EnumerateObject().Select(property => property.Name).Should()
            .BeEquivalentTo(["id", "login", "firstName", "lastName", "role", "state"]);
        account.Deserialize<AccountDto>(new JsonSerializerOptions(JsonSerializerDefaults.Web)).Should()
            .Be(new AccountDto(id, "admin01", "Иван", "Петров", "Administrator", "Active"));
    }

    [Fact]
    public async Task Name_search_trims_input_ignores_case_and_combines_with_role_and_state()
    {
        await SignInAsync();
        var firstNameMatch = await SeedAccountAsync("first01", "Мария", "Орлова", AccountRole.Chef);
        var lastNameMatch = await SeedAccountAsync("last01", "Анна", "Марина", AccountRole.Chef);
        await SeedAccountAsync("manager01", "Мария", "Иванова", AccountRole.Manager);
        await SeedAccountAsync("maria01", "Анна", "Орлова", AccountRole.Chef);
        var deleted = await SeedAccountAsync("deleted01", "Мария", "Иванова", AccountRole.Chef);
        await SetAccountStateAsync(deleted, AccountState.Deleted);

        var page = await ReadPageAsync($"/accounts?role=Chef&search={Uri.EscapeDataString("  мАРи  ")}");
        var loginOnly = await ReadPageAsync("/accounts?search=maria");

        ItemIds(page).Should().Equal(lastNameMatch, firstNameMatch);
        page.GetProperty("totalCount").GetInt64().Should().Be(2);
        ItemIds(loginOnly).Should().BeEmpty();
        loginOnly.GetProperty("totalCount").GetInt64().Should().Be(0);
    }

    [Fact]
    public async Task Name_search_treats_pattern_characters_as_literal_text()
    {
        await SignInAsync();
        var literal = await SeedAccountAsync("literal01", @"A%_!\B", "Example", AccountRole.Chef);
        await SeedAccountAsync("other01", @"AXY!\B", "Example", AccountRole.Chef);

        var page = await ReadPageAsync($"/accounts?search={Uri.EscapeDataString(@"%_!\b")}");

        ItemIds(page).Should().Equal(literal);
        page.GetProperty("totalCount").GetInt64().Should().Be(1);
    }

    [Fact]
    public async Task Pagination_orders_by_last_name_first_name_and_Id()
    {
        await SignInAsync();
        var first = await SeedAccountAsync("first01", "Zoe", "Able", AccountRole.Chef);
        var second = await SeedAccountAsync("second01", "Alice", "Baker", AccountRole.Chef);
        var tiedA = await SeedAccountAsync("tieda01", "Beth", "Baker", AccountRole.Chef);
        var tiedB = await SeedAccountAsync("tiedb01", "Beth", "Baker", AccountRole.Chef);
        var tied = new[] { tiedA, tiedB }.Order().ToArray();

        var page1 = await ReadPageAsync("/accounts?role=Chef&search=%20%09&pageSize=3");
        var page2 = await ReadPageAsync("/accounts?role=Chef&page=2&pageSize=3");
        var beyondEnd = await ReadPageAsync("/accounts?role=Chef&page=2147483647&pageSize=100");

        ItemIds(page1).Should().Equal(first, second, tied[0]);
        ItemIds(page2).Should().Equal(tied[1]);
        page2.GetProperty("page").GetInt32().Should().Be(2);
        page2.GetProperty("pageSize").GetInt32().Should().Be(3);
        ItemIds(beyondEnd).Should().BeEmpty();
        foreach (var page in new[] { page1, page2, beyondEnd })
        {
            page.GetProperty("totalCount").GetInt64().Should().Be(4);
        }
    }

    [Fact]
    public async Task Page_and_count_agree_during_concurrent_Account_changes()
    {
        await SignInAsync();
        await SeedAccountAsync("first01", "Alice", "Example", AccountRole.Chef);
        var second = await SeedAccountAsync("second01", "Beth", "Example", AccountRole.Chef);

        const string url = "/accounts?role=Chef&page=2&pageSize=1";
        for (var iteration = 0; iteration < 20; iteration++)
        {
            var read = ReadPageAsync(url);
            var state = iteration % 2 == 0 ? AccountState.Deleted : AccountState.Active;
            await Task.WhenAll(read, SetAccountStateAsync(second, state));

            var page = await read;
            var items = ItemIds(page);
            if (items.Length == 0)
            {
                page.GetProperty("totalCount").GetInt64().Should().Be(1);
            }
            else
            {
                items.Should().Equal(second);
                page.GetProperty("totalCount").GetInt64().Should().Be(2);
            }
        }
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("page=abc")]
    [InlineData("page=2147483648")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("pageSize=1.5")]
    [InlineData("role=")]
    [InlineData("role=chef")]
    [InlineData("role=0")]
    [InlineData("role=Owner")]
    public async Task Invalid_pagination_or_role_returns_a_validation_error(string query)
    {
        await SignInAsync();

        await AssertListErrorAsync($"/accounts?{query}", HttpStatusCode.BadRequest, "Validation");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("unknown-session")]
    public async Task List_requires_a_valid_session(string? token)
    {
        if (token is not null)
        {
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        await AssertListErrorAsync("/accounts", HttpStatusCode.Unauthorized, "Unauthorized");
    }

    [Theory]
    [InlineData(AccountRole.Chef)]
    [InlineData(AccountRole.Manager)]
    public async Task List_requires_the_Administrator_role(AccountRole role)
    {
        await SignInAsync(role);

        await AssertListErrorAsync("/accounts", HttpStatusCode.Forbidden, "Forbidden");
    }

    [Fact]
    public async Task List_returns_a_temporary_error_when_PostgreSQL_is_unavailable()
    {
        await SignInAsync();
        await _factory.PauseDatabaseAsync();
        try
        {
            await AssertListErrorAsync("/accounts", HttpStatusCode.ServiceUnavailable, "ServiceUnavailable");
        }
        finally
        {
            await _factory.ResumeDatabaseAsync();
        }
    }

    private static Guid[] ItemIds(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()).ToArray();

    private async Task SetAccountStateAsync(Guid id, AccountState state)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        await db.Accounts.Where(account => account.Id == id)
            .ExecuteUpdateAsync(updates => updates.SetProperty(account => account.State, state), Cancellation);
    }

    private async Task AssertListErrorAsync(string url, HttpStatusCode status, string errorType)
    {
        using var response = await _client.GetAsync(url, Cancellation);
        response.StatusCode.Should().Be(status);
        var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        envelope.GetProperty("isError").GetBoolean().Should().BeTrue();
        envelope.GetProperty("result").ValueKind.Should().Be(JsonValueKind.Null);
        envelope.GetProperty("error").GetProperty("type").GetString().Should().Be(errorType);
    }

    private async Task<JsonElement> ReadPageAsync(string url)
    {
        using var response = await _client.GetAsync(url, Cancellation);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        envelope.GetProperty("isError").GetBoolean().Should().BeFalse();
        envelope.GetProperty("error").ValueKind.Should().Be(JsonValueKind.Null);
        return envelope.GetProperty("result");
    }

    private async Task<Guid> SignInAsync(AccountRole role = AccountRole.Administrator)
    {
        var id = await SeedAccountAsync("admin01", "Иван", "Петров", role);
        using var response = await _client.PostAsJsonAsync("/login", new LoginRequest("admin01", Password), Cancellation);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var envelope = await response.Content.ReadFromJsonAsync<JsonElement>(Cancellation);
        var token = envelope.GetProperty("result").GetProperty("token").GetString();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return id;
    }

    private async Task<Guid> SeedAccountAsync(string login, string firstName, string lastName, AccountRole role)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var account = Account.Create(Login.Create(login).Value, Name.Create(firstName, lastName).Value, role);
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Account>>();
        account.SetPasswordHash(hasher.HashPassword(account, Password));

        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        db.Accounts.Add(account);
        await db.SaveChangesAsync(Cancellation);
        return account.Id;
    }
}
