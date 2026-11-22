using CatalogService.Contracts.Products;
using System.Net;
using System.Net.Http.Json;
using AuthService.Contracts.Accounts;
using AuthService.Contracts.Communication;
using AuthService.Contracts.Sessions;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;
using Godleback.Shared.Framework.Results;

namespace CatalogService.IntegrationTests;

public sealed class AuthServiceDouble : IAuthServiceCommunication
{
    public const string Token = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    public const string RejectedToken = "BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB";

    public Guid AccountId { get; set; } = Guid.NewGuid();
    public string Role { get; set; } = "Manager";
    public Dictionary<Guid, CatalogAccountDto> AccountNames { get; } = [];

    public HttpMessageHandler CreateAccountNameHandler() => new AccountNameHandler(this);

    private sealed class AccountNameHandler(AuthServiceDouble service) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Headers.Authorization?.Parameter != Token ||
                request.RequestUri is not { } uri ||
                !uri.AbsolutePath.StartsWith("/internal/account-names/", StringComparison.Ordinal) ||
                !Guid.TryParse(uri.Segments[^1], out var accountId))
            {
                throw new InvalidOperationException("Unexpected AuthService account name request.");
            }

            if (!service.AccountNames.TryGetValue(accountId, out var account))
            {
                var error = Error.ServiceUnavailable(new ErrorMessage("auth.unavailable", "Unavailable"));
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                {
                    Content = JsonContent.Create(Envelope.Failure(error)),
                });
            }

            var body = new { Result = new { Id = accountId, account.State, account.DisplayName } };
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(body),
            });
        }
    }
    public Error? SessionError { get; set; }

    public void Reset()
    {
        AccountId = Guid.NewGuid();
        Role = "Manager";
        AccountNames.Clear();
        SessionError = null;
    }

    public Task<Result<SessionResponse, Error>> GetCurrentSessionAsync(
        string token, CancellationToken cancellationToken)
    {
        Result<SessionResponse, Error> result = token switch
        {
            RejectedToken => Error.Unauthorized(
                new ErrorMessage("session.invalid", "Сессия недействительна. Войдите снова.")),
            Token when SessionError is { } error => error,
            Token => new SessionResponse(Guid.NewGuid(), DateTime.UtcNow.AddHours(1), AccountId,
                "test_user", "Test", "User", Role),
            _ => throw new InvalidOperationException("Unexpected AuthService token."),
        };
        return Task.FromResult(result);
    }

    public Task<Result<AccountDto, Error>> RegisterAccountAsync(
        RegisterAccountRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<Result<LoginResponse, Error>> LoginAccountAsync(
        LoginRequest request, CancellationToken cancellationToken) => throw new NotSupportedException();

    public Task<Result<LogoutResponse, Error>> LogoutSessionAsync(
        string token, CancellationToken cancellationToken) => throw new NotSupportedException();
}
