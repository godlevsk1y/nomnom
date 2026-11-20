using AuthService.Domain.Models;

namespace AuthService.Core.Features.Accounts;

public interface IAccountsRepository
{
    Task AddAsync(Account account, CancellationToken cancellationToken);

    // Requires an active transaction; holds the Account row lock until transaction completion.
    Task<Account?> FindByLoginForUpdateAsync(string login, CancellationToken cancellationToken);
}
