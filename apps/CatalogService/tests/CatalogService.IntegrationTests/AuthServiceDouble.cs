using AuthService.Contracts.Accounts;
using AuthService.Contracts.Communication;
using AuthService.Contracts.Sessions;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.IntegrationTests;

public sealed class AuthServiceDouble : IAuthServiceCommunication
{
    public const string Token = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    public const string RejectedToken = "BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB";

    public string Role { get; set; } = "Manager";
    public Error? SessionError { get; set; }

    public void Reset()
    {
        Role = "Manager";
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
            Token => new SessionResponse(Guid.NewGuid(), DateTime.UtcNow.AddHours(1), Guid.NewGuid(),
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
