using AuthService.Contracts.Accounts;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Contracts.Communication;

public interface IAuthServiceCommunication
{
    Task<Result<AccountDto, Error>> RegisterAccountAsync(
        RegisterAccountRequest request, CancellationToken cancellationToken);
}
