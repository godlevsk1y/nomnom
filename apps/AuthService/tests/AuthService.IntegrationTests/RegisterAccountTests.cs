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
        response.Content.Headers.ContentType.Should().NotBeNull();
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.EnumerateObject().Select(property => property.Name).Should()
            .BeEquivalentTo(["result", "error", "isError", "timeGenerated"]);
        var result = body.RootElement.GetProperty("result");
        result.EnumerateObject().Select(property => property.Name).Should()
            .BeEquivalentTo(["id", "login", "firstName", "lastName", "role", "state"]);
        result.GetProperty("id").GetGuid().Should().NotBeEmpty();
        result.GetProperty("login").GetString().Should().Be("chef01");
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
    [InlineData(nameof(RegisterAccountRequest.FirstName), null)]
    [InlineData(nameof(RegisterAccountRequest.FirstName), "")]
    [InlineData(nameof(RegisterAccountRequest.FirstName), "   ")]
    [InlineData(nameof(RegisterAccountRequest.LastName), null)]
    [InlineData(nameof(RegisterAccountRequest.LastName), "")]
    [InlineData(nameof(RegisterAccountRequest.LastName), "   ")]
    [InlineData(nameof(RegisterAccountRequest.Login), null)]
    [InlineData(nameof(RegisterAccountRequest.Login), "")]
    [InlineData(nameof(RegisterAccountRequest.Login), "   ")]
    [InlineData(nameof(RegisterAccountRequest.Login), "abcd")]
    [InlineData(nameof(RegisterAccountRequest.Login), "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    [InlineData(nameof(RegisterAccountRequest.Login), "шеф01")]
    [InlineData(nameof(RegisterAccountRequest.Login), "chef 01")]
    [InlineData(nameof(RegisterAccountRequest.Login), "chef/01")]
    [InlineData(nameof(RegisterAccountRequest.Login), "chef01\nextra")]
    [InlineData(nameof(RegisterAccountRequest.Password), null)]
    [InlineData(nameof(RegisterAccountRequest.Password), "")]
    [InlineData(nameof(RegisterAccountRequest.Password), "A1!ab")]
    [InlineData(nameof(RegisterAccountRequest.Password), "secret1!")]
    [InlineData(nameof(RegisterAccountRequest.Password), "Secret!!")]
    [InlineData(nameof(RegisterAccountRequest.Password), "Secret12")]
    [InlineData(nameof(RegisterAccountRequest.Password), "Secret1&")]
    [InlineData(nameof(RegisterAccountRequest.PasswordConfirmation), null)]
    [InlineData(nameof(RegisterAccountRequest.PasswordConfirmation), "")]
    [InlineData(nameof(RegisterAccountRequest.PasswordConfirmation), "Secret2!")]
    public async Task Invalid_registration_returns_field_errors_without_reserving_the_login(string field, string? value)
    {
        var request = ValidRequest();
        request[field] = value;

        using var response = await _client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType.Should().NotBeNull();
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        AssertLowerCamelCaseKeys(body.RootElement);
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
        request[nameof(RegisterAccountRequest.Role)] = role;
        using var response = await _client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
        response.Content.Headers.ContentType.Should().NotBeNull();
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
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
        request[nameof(RegisterAccountRequest.Role)] = role;
        using var response = await _client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        response.Content.Headers.ContentType.Should().NotBeNull();
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("error").GetProperty("messages").EnumerateArray()
            .Should().Contain(message => message.GetProperty("invalidField").GetString() == nameof(RegisterAccountRequest.Role));
    }

    [Fact]
    public async Task Login_comparison_ignores_case_and_surrounding_whitespace()
    {
        using var created = await _client.PostAsJsonAsync("/auth/register", ValidRequest(), TestContext.Current.CancellationToken);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var duplicate = ValidRequest();
        duplicate[nameof(RegisterAccountRequest.Login)] = "  cHeF01  ";
        using var response = await _client.PostAsJsonAsync("/auth/register", duplicate, TestContext.Current.CancellationToken);
        await AssertLoginUnavailableAsync(response);
    }

    [Fact]
    public async Task Concurrent_registrations_with_the_same_login_create_one_Account()
    {
        var first = ValidRequest();
        var second = ValidRequest();
        second[nameof(RegisterAccountRequest.Login)] = "cHeF01";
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
            Name.Create("Анна", "Иванова").Value,
            AccountRole.Chef);
        account.SetPasswordHash("seed-only-not-a-credential");
        db.Accounts.Add(account);
        db.Entry(account).Property(existing => existing.State).CurrentValue = AccountState.Deleted;
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var request = ValidRequest();
        request[nameof(RegisterAccountRequest.Login)] = "  CHEF01  ";
        using var response = await _client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);
        await AssertLoginUnavailableAsync(response);
    }

    private static async Task AssertLoginUnavailableAsync(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        response.Content.Headers.ContentType.Should().NotBeNull();
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        AssertLowerCamelCaseKeys(body.RootElement);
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
        response.Content.Headers.ContentType.Should().NotBeNull();
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        AssertLowerCamelCaseKeys(body.RootElement);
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
        response.Content.Headers.ContentType.Should().NotBeNull();
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        AssertLowerCamelCaseKeys(body.RootElement);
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
        request[nameof(RegisterAccountRequest.Login)] = login;
        request[nameof(RegisterAccountRequest.Password)] = password;
        request[nameof(RegisterAccountRequest.PasswordConfirmation)] = password;
        using var response = await _client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Typed_registration_operation_preserves_Account_data_and_remote_business_errors()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{nameof(AuthServiceOptions)}:{nameof(AuthServiceOptions.BaseAddress)}"] = "http://localhost/",
            [$"{nameof(AuthServiceOptions)}:{nameof(AuthServiceOptions.Timeout)}"] = "00:00:10",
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
        registered.Value.Login.Should().Be("chef01");
        registered.Value.Role.Should().Be("Manager");
        var duplicate = await communication.RegisterAccountAsync(request, TestContext.Current.CancellationToken);
        duplicate.IsFailure.Should().BeTrue();
        duplicate.Error.Messages.Should().ContainSingle(message => message.Code == "account.login.unavailable");
    }

    [Fact]
    public async Task Non_Latin_login_cannot_become_valid_through_case_conversion()
    {
        var request = ValidRequest();
        request[nameof(RegisterAccountRequest.Login)] = "Khef01";
        using var response = await _client.PostAsJsonAsync("/auth/register", request, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("PUT", "application/json", HttpStatusCode.MethodNotAllowed)]
    [InlineData("POST", "text/plain", HttpStatusCode.UnsupportedMediaType)]
    public async Task Transport_rejections_preserve_HTTP_status_and_return_camelCase_Envelopes(
        string method, string mediaType, HttpStatusCode status)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), "/auth/register")
        {
            Content = new StringContent(JsonSerializer.Serialize(ValidRequest()), System.Text.Encoding.UTF8, mediaType),
        };
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(status);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/json");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        AssertLowerCamelCaseKeys(body.RootElement);
        body.RootElement.GetProperty("error").GetProperty("type").GetString().Should().Be("BadRequest");
        if (status == HttpStatusCode.MethodNotAllowed)
        {
            response.Content.Headers.Allow.Should().Contain("POST");
        }
    }

    private static void AssertLowerCamelCaseKeys(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                property.Name.Should().MatchRegex("^[a-z][a-zA-Z0-9]*$");
                AssertLowerCamelCaseKeys(property.Value);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray()) AssertLowerCamelCaseKeys(item);
        }
    }

    private static Dictionary<string, string?> ValidRequest() => new()
    {
        [nameof(RegisterAccountRequest.FirstName)] = "Анна",
        [nameof(RegisterAccountRequest.LastName)] = "Иванова",
        [nameof(RegisterAccountRequest.Login)] = "Chef01",
        [nameof(RegisterAccountRequest.Password)] = "Secret1!",
        [nameof(RegisterAccountRequest.PasswordConfirmation)] = "Secret1!",
    };
}
