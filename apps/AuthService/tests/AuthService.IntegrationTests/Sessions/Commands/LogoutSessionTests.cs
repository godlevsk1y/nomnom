using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using AuthService.Contracts.Accounts;
using AuthService.Contracts.Communication;
using AuthService.Contracts.Communication.Http;
using AuthService.Infrastructure.Postgres;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AuthService.IntegrationTests.Sessions.Commands;

public sealed class LogoutSessionTests : IClassFixture<AuthServiceTestWebFactory>, IAsyncLifetime
{
    private readonly AuthServiceTestWebFactory _factory;
    private readonly HttpClient _client;

    public LogoutSessionTests(AuthServiceTestWebFactory factory)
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
    public async Task Sign_out_ends_only_the_matching_session_and_repeated_sign_out_returns_the_same_acknowledgement()
    {
        var first = await SignInAsync();
        var second = await SignInAsync(register: false);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            using var request = SessionRequest(HttpMethod.Delete, first);
            using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            body.RootElement.GetProperty("isError").GetBoolean().Should().BeFalse();
            body.RootElement.GetProperty("result").GetProperty("signedOut").GetBoolean().Should().BeTrue();
        }

        using var endedRequest = SessionRequest(HttpMethod.Get, first);
        using var ended = await _client.SendAsync(endedRequest, TestContext.Current.CancellationToken);
        ended.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        using var survivingRequest = SessionRequest(HttpMethod.Get, second);
        using var surviving = await _client.SendAsync(survivingRequest, TestContext.Current.CancellationToken);
        surviving.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Database_unavailability_returns_a_temporary_error_and_preserves_the_session()
    {
        var token = await SignInAsync();
        await _factory.PauseDatabaseAsync();
        try
        {
            using var request = SessionRequest(HttpMethod.Delete, token);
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

    [Fact]
    public async Task Typed_session_operations_preserve_the_session_summary_and_remote_errors()
    {
        await using var provider = CreateCommunicationProvider(TimeSpan.FromSeconds(10));
        var communication = provider.GetRequiredService<IAuthServiceCommunication>();
        var token = await SignInAsync();

        var session = await communication.GetCurrentSessionAsync(token, TestContext.Current.CancellationToken);
        session.IsSuccess.Should().BeTrue();
        session.Value.Login.Should().Be("chef01");
        session.Value.Role.Should().Be("Chef");
        var ended = await communication.LogoutSessionAsync(token, TestContext.Current.CancellationToken);
        ended.IsSuccess.Should().BeTrue();
        ended.Value.SignedOut.Should().BeTrue();
        var repeated = await communication.LogoutSessionAsync(token, TestContext.Current.CancellationToken);
        repeated.IsSuccess.Should().BeTrue();
        var rejected = await communication.GetCurrentSessionAsync(token, TestContext.Current.CancellationToken);
        rejected.IsFailure.Should().BeTrue();
        rejected.Error.Messages.Should().ContainSingle(message => message.Code == "session.invalid");
    }

    [Fact]
    public async Task A_typed_session_timeout_remains_distinct_from_an_invalid_session()
    {
        var token = await SignInAsync();
        await using var provider = CreateCommunicationProvider(TimeSpan.FromMilliseconds(100));
        var communication = provider.GetRequiredService<IAuthServiceCommunication>();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
            await db.Database.ExecuteSqlRawAsync("LOCK TABLE sessions IN ACCESS EXCLUSIVE MODE", TestContext.Current.CancellationToken);

            var result = await communication.GetCurrentSessionAsync(token, TestContext.Current.CancellationToken);

            result.IsFailure.Should().BeTrue();
            result.Error.Messages.Should().ContainSingle(message => message.Code == "auth.timeout");
        }

        using var request = SessionRequest(HttpMethod.Get, token);
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Typed_session_operations_propagate_caller_cancellation(bool signOut)
    {
        var token = await SignInAsync();
        await using var provider = CreateCommunicationProvider(TimeSpan.FromSeconds(10));
        var communication = provider.GetRequiredService<IAuthServiceCommunication>();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        Func<Task> action = async () =>
        {
            if (signOut) await communication.LogoutSessionAsync(token, cancellation.Token);
            else await communication.GetCurrentSessionAsync(token, cancellation.Token);
        };

        await action.Should().ThrowAsync<OperationCanceledException>();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Basic abc")]
    [InlineData("Bearer")]
    [InlineData("Bearer bad-token")]
    public async Task Missing_or_malformed_Bearer_headers_do_not_confirm_sign_out(string? authorization)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, "/session");
        if (authorization is not null) request.Headers.TryAddWithoutValidation("Authorization", authorization);

        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.Should().ContainSingle(header => header.Scheme == "Bearer");
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("error").GetProperty("type").GetString().Should().Be("Unauthorized");
    }

    [Fact]
    public async Task Unknown_and_expired_tokens_receive_the_sign_out_acknowledgement()
    {
        var token = await SignInAsync();
        _factory.Time.UtcNow = new DateTimeOffset(2026, 12, 20, 12, 0, 0, TimeSpan.Zero);

        foreach (var bearer in new[] { token, new string('a', 43) })
        {
            using var request = SessionRequest(HttpMethod.Delete, bearer);
            using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            body.RootElement.GetProperty("result").GetProperty("signedOut").GetBoolean().Should().BeTrue();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Failed_sign_out_persistence_does_not_confirm_revocation_or_end_the_session(bool failOnCommit)
    {
        var token = await SignInAsync();
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AuthServiceDbContext>();
        await db.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION reject_session_delete() RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN RAISE EXCEPTION 'Simulated storage failure' USING ERRCODE = '53300'; END;
            $$;
            """, TestContext.Current.CancellationToken);
        var triggerSql = failOnCommit
            ? """
              CREATE CONSTRAINT TRIGGER reject_session_delete AFTER DELETE ON sessions
              DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION reject_session_delete();
              """
            : """
              CREATE TRIGGER reject_session_delete BEFORE DELETE ON sessions
              FOR EACH ROW EXECUTE FUNCTION reject_session_delete();
              """;
        await db.Database.ExecuteSqlRawAsync(triggerSql, TestContext.Current.CancellationToken);
        try
        {
            using var request = SessionRequest(HttpMethod.Delete, token);
            using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
            response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            body.RootElement.GetProperty("error").GetProperty("type").GetString().Should().Be("ServiceUnavailable");
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("DROP TRIGGER reject_session_delete ON sessions; DROP FUNCTION reject_session_delete();",
                TestContext.Current.CancellationToken);
        }

        using var survivingRequest = SessionRequest(HttpMethod.Get, token);
        using var surviving = await _client.SendAsync(survivingRequest, TestContext.Current.CancellationToken);
        surviving.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(false, "{")]
    [InlineData(false, "{}")]
    [InlineData(false, "{\"result\":{}}")]
    [InlineData(true, "{")]
    [InlineData(true, "{}")]
    [InlineData(true, "{\"result\":{\"signedOut\":false}}")]
    public async Task Typed_session_operations_reject_malformed_missing_and_incompatible_responses(bool signOut, string body)
    {
        var token = await SignInAsync();
        await using var provider = CreateCommunicationProvider(TimeSpan.FromSeconds(10), response =>
        {
            response.Content.Dispose();
            response.Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json");
        });
        var communication = provider.GetRequiredService<IAuthServiceCommunication>();

        var error = signOut
            ? (await communication.LogoutSessionAsync(token, TestContext.Current.CancellationToken)).Error
            : (await communication.GetCurrentSessionAsync(token, TestContext.Current.CancellationToken)).Error;

        error.Messages.Should().ContainSingle(message => message.Code == "auth.invalid_response");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task A_lost_session_response_returns_a_transport_error_without_claiming_the_server_outcome(
        bool signOut, bool ioFailure)
    {
        var token = await SignInAsync();
        await using var provider = CreateCommunicationProvider(TimeSpan.FromSeconds(10), _ =>
        {
            if (ioFailure) throw new IOException("Simulated connection loss");
            throw new HttpRequestException("Simulated connection loss");
        });
        var communication = provider.GetRequiredService<IAuthServiceCommunication>();

        var error = signOut
            ? (await communication.LogoutSessionAsync(token, TestContext.Current.CancellationToken)).Error
            : (await communication.GetCurrentSessionAsync(token, TestContext.Current.CancellationToken)).Error;

        error.Messages.Should().ContainSingle(message => message.Code == "auth.unavailable");
        using var request = SessionRequest(HttpMethod.Get, token);
        using var response = await _client.SendAsync(request, TestContext.Current.CancellationToken);
        response.StatusCode.Should().Be(signOut ? HttpStatusCode.Unauthorized : HttpStatusCode.OK);
    }

    private sealed class ResponseOverrideHandler(Action<HttpResponseMessage> changeResponse) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = await base.SendAsync(request, cancellationToken);
            try
            {
                changeResponse(response);
                return response;
            }
            catch
            {
                response.Dispose();
                throw;
            }
        }
    }

    private ServiceProvider CreateCommunicationProvider(TimeSpan timeout, Action<HttpResponseMessage>? changeResponse = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{nameof(AuthServiceOptions)}:{nameof(AuthServiceOptions.BaseAddress)}"] = "http://localhost/",
            [$"{nameof(AuthServiceOptions)}:{nameof(AuthServiceOptions.Timeout)}"] = timeout.ToString("c"),
        }).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthService(configuration);
        var clientBuilder = services.AddHttpClient(nameof(IAuthServiceCommunication), client =>
                client.DefaultRequestHeaders.Add("X-Test-Client-IP", "198.51.100.3"))
            .ConfigurePrimaryHttpMessageHandler(() => _factory.Server.CreateHandler());
        if (changeResponse is not null)
        {
            clientBuilder.AddHttpMessageHandler(() => new ResponseOverrideHandler(changeResponse));
        }
        return services.BuildServiceProvider();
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
