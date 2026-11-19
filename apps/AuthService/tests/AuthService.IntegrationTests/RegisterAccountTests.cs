using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AuthService.Contracts.Accounts;
using AuthService.Contracts.Communication;
using AuthService.Contracts.Communication.Http;
using AuthService.Domain.Models;
using AuthService.Domain.ValueObjects;
using AuthService.Infrastructure.Postgres;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using FluentAssertions;
using Xunit;

namespace AuthService.IntegrationTests;

public sealed class RegisterAccountTests : IClassFixture<AuthServiceTestWebFactory>, IAsyncLifetime
{
    private readonly AuthServiceTestWebFactory _factory;
    private readonly HttpClient _client;

    public RegisterAccountTests(AuthServiceTestWebFactory factory)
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
    public async Task Valid_registration_returns_an_active_Chef_without_a_session()
    {
        var request = new
        {
            FirstName = "Анна", LastName = "Иванова", Login = "  Chef01  ",
            Password = "Secret1!", PasswordConfirmation = "Secret1!",
        };

        using var response = await _client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        var result = body.RootElement.GetProperty("result");
        result.GetProperty("id").GetGuid().Should().NotBeEmpty();
        result.GetProperty("login").GetString().Should().Be("Chef01");
        result.GetProperty("firstName").GetString().Should().Be("Анна");
        result.GetProperty("lastName").GetString().Should().Be("Иванова");
        result.GetProperty("role").GetString().Should().Be("Chef");
        result.GetProperty("state").GetString().Should().Be("Active");
        body.RootElement.GetProperty("isError").GetBoolean().Should().BeFalse();
        response.Headers.Should().NotContainKey("Set-Cookie");
        result.TryGetProperty("token", out _).Should().BeFalse();
        result.TryGetProperty("password", out _).Should().BeFalse();
        result.TryGetProperty("passwordHash", out _).Should().BeFalse();
    }
    [Theory]
    [InlineData("FirstName", null)]
    [InlineData("FirstName", "")]
    [InlineData("FirstName", "   ")]
    [InlineData("LastName", null)]
    [InlineData("LastName", "")]
    [InlineData("LastName", "   ")]
    [InlineData("Login", null)]
    [InlineData("Login", "")]
    [InlineData("Login", "   ")]
    [InlineData("Login", "abcd")]
    [InlineData("Login", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData("Login", "шеф01")]
    [InlineData("Login", "chef 01")]
    [InlineData("Login", "chef/01")]
    [InlineData("Login", "chef01\nextra")]
    [InlineData("Password", null)]
    [InlineData("Password", "")]
    [InlineData("Password", "A1!ab")]
    [InlineData("Password", "secret1!")]
    [InlineData("Password", "Secret!!")]
    [InlineData("Password", "Secret12")]
    [InlineData("Password", "Secret1&")]
    [InlineData("PasswordConfirmation", null)]
    [InlineData("PasswordConfirmation", "")]
    [InlineData("PasswordConfirmation", "Secret2!")]
    public async Task Invalid_registration_returns_field_errors_without_reserving_the_login(string field, string? value)
    {
        var request = ValidRequest();
        request[field] = value;

        using var response = await _client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("isError").GetBoolean().Should().BeTrue();
        body.RootElement.GetProperty("error").GetProperty("messages").EnumerateArray()
            .Should().Contain(message => message.GetProperty("invalidField").GetString() == field);
        using var corrected = await _client.PostAsJsonAsync("/auth/register", ValidRequest(), TestContext.Current.CancellationToken);
        corrected.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Theory]
    [InlineData("Chef")]
    [InlineData("Manager")]
    public async Task Registration_assigns_the_requested_public_role(string role)
    {
        var request = ValidRequest();
        request["Role"] = role;
        using var response = await _client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("result").GetProperty("role").GetString().Should().Be(role);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Administrator")]
    [InlineData("Admin")]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("2")]
    [InlineData("Chef, Manager")]
    public async Task Registration_rejects_unavailable_roles(string? role)
    {
        var request = ValidRequest();
        request["Role"] = role;
        using var response = await _client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("error").GetProperty("messages").EnumerateArray()
            .Should().Contain(message => message.GetProperty("invalidField").GetString() == "Role");
    }

    [Fact]
    public async Task Login_comparison_ignores_case_and_surrounding_whitespace()
    {
        using var created = await _client.PostAsJsonAsync("/auth/register", ValidRequest(), TestContext.Current.CancellationToken);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var duplicate = ValidRequest();
        duplicate["Login"] = "  cHeF01  ";
        using var response = await _client.PostAsJsonAsync("/auth/register", duplicate, TestContext.Current.CancellationToken);
        await AssertLoginUnavailableAsync(response);
    }

    [Fact]
    public async Task Concurrent_registrations_with_the_same_login_create_one_Account()
    {
        var first = ValidRequest();
        var second = ValidRequest();
        second["Login"] = "cHeF01";
        var responses = await Task.WhenAll(
            _client.PostAsJsonAsync("/auth/register", first, TestContext.Current.CancellationToken),
            _client.PostAsJsonAsync("/auth/register", second, TestContext.Current.CancellationToken));
        try
        {
            responses.Select(response => response.StatusCode).Should()
                .BeEquivalentTo([HttpStatusCode.Created, HttpStatusCode.Conflict]);
            await AssertLoginUnavailableAsync(responses.Single(response => response.StatusCode == HttpStatusCode.Conflict));
        }
        finally
        {
            foreach (var response in responses) response.Dispose();
        }
    }

    [Fact]
    public async Task A_deleted_Account_keeps_its_login_reserved()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        var account = Account.Create(Login.Create("Chef01").Value,
            PersonalName.Create("Анна", "FirstName").Value, PersonalName.Create("Иванова", "LastName").Value,
            AccountRole.Chef);
        account.SetPasswordHash("seed-only-not-a-credential");
        db.Accounts.Add(account);
        db.Entry(account).Property(existing => existing.State).CurrentValue = AccountState.Deleted;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var request = ValidRequest();
        request["Login"] = "  CHEF01  ";
        using var response = await _client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);
        await AssertLoginUnavailableAsync(response);
    }

    private static async Task AssertLoginUnavailableAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("isError").GetBoolean().Should().BeTrue();
        body.RootElement.GetProperty("error").GetProperty("messages")[0].GetProperty("code")
            .GetString().Should().Be("account.login.unavailable");
    }

    [Fact]
    public async Task The_sixth_registration_request_returns_a_retry_delay_and_does_not_affect_another_IP()
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var accepted = await _client.PostAsJsonAsync("/auth/register", new { }, TestContext.Current.CancellationToken);
            accepted.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }

        using var response = await _client.PostAsJsonAsync("/auth/register", ValidRequest(), TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter.Should().NotBeNull();
        response.Headers.RetryAfter!.Delta.Should().BeGreaterThan(TimeSpan.Zero).And.BeLessThanOrEqualTo(TimeSpan.FromMinutes(1));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("isError").GetBoolean().Should().BeTrue();
        body.RootElement.GetProperty("error").GetProperty("type").GetString().Should().Be("TooManyRequests");
        using var otherClient = _factory.CreateRegistrationClient();
        using var otherResponse = await otherClient.PostAsJsonAsync("/auth/register", ValidRequest(), TestContext.Current.CancellationToken);
        otherResponse.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"role\":2}")]
    [InlineData("{\"login\":5}")]
    public async Task Invalid_JSON_returns_an_error_Envelope(string json)
    {
        using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        using var response = await _client.PostAsync("/auth/register", content, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("isError").GetBoolean().Should().BeTrue();
        body.RootElement.GetProperty("error").GetProperty("type").GetString().Should().Be("Validation");
    }

    [Theory]
    [InlineData("abcde", "Abcd1!")]
    [InlineData("A_b-c.d9", "Abcd1@")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "Abcd1#")]
    [InlineData("Chef01", "Abcd1$")]
    [InlineData("Chef01", "Abcd1%")]
    [InlineData("Chef01", "Abcd1^")]
    public async Task Registration_accepts_login_boundaries_and_each_password_symbol(string login, string password)
    {
        var request = ValidRequest();
        request["Login"] = login;
        request["Password"] = password;
        request["PasswordConfirmation"] = password;
        using var response = await _client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Typed_registration_operation_preserves_Account_data_and_remote_business_errors()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AuthServiceOptions:BaseAddress"] = "http://localhost/",
            ["AuthServiceOptions:Timeout"] = "00:00:10",
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthService(configuration);
        services.AddHttpClient(nameof(IAuthServiceCommunication), client =>
            client.DefaultRequestHeaders.Add("X-Test-Client-IP", "198.51.100.1"))
            .ConfigurePrimaryHttpMessageHandler(() => _factory.Server.CreateHandler());
        await using var provider = services.BuildServiceProvider();
        var communication = provider.GetRequiredService<IAuthServiceCommunication>();
        var request = new RegisterAccountRequest("Анна", "Иванова", "Chef01", "Secret1!", "Secret1!", "Manager");

        var registered = await communication.RegisterAccountAsync(request, TestContext.Current.CancellationToken);
        registered.IsSuccess.Should().BeTrue();
        registered.Value.Id.Should().NotBeEmpty();
        registered.Value.Role.Should().Be("Manager");
        var duplicate = await communication.RegisterAccountAsync(request, TestContext.Current.CancellationToken);
        duplicate.IsFailure.Should().BeTrue();
        duplicate.Error.Messages.Should().ContainSingle(message => message.Code == "account.login.unavailable");
    }

    private static Dictionary<string, string?> ValidRequest() => new()
    {
        ["FirstName"] = "Анна", ["LastName"] = "Иванова", ["Login"] = "Chef01",
        ["Password"] = "Secret1!", ["PasswordConfirmation"] = "Secret1!",
    };

}
