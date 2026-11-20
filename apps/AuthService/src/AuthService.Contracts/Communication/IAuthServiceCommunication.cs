using AuthService.Contracts.Accounts;
using AuthService.Contracts.Sessions;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Contracts.Communication;

public interface IAuthServiceCommunication
{
    Task<Result<AccountDto, Error>> RegisterAccountAsync(
        RegisterAccountRequest request, CancellationToken cancellationToken);

    Task<Result<LoginResponse, Error>> LoginAccountAsync(
        LoginRequest request, CancellationToken cancellationToken);

    Task<Result<SessionResponse, Error>> GetCurrentSessionAsync(
        string token, CancellationToken cancellationToken);

    Task<Result<LogoutResponse, Error>> LogoutSessionAsync(
        string token, CancellationToken cancellationToken);
}
