using AuthService.Domain.Models;

namespace AuthService.Core.Features.Accounts;

public interface IAccountsRepository
{
    Task AddAsync(Account account, CancellationToken cancellationToken);

    // Acquire in the transaction before locking Account rows for role changes or deletion.
    Task LockActiveAdministratorChangesAsync(CancellationToken cancellationToken);

    Task<bool> HasOtherActiveAdministratorAsync(Guid accountId, CancellationToken cancellationToken);

    // Requires an active transaction; holds the Account row lock until transaction completion.
    Task<Account?> FindActiveByIdForUpdateAsync(Guid accountId, CancellationToken cancellationToken);

    // Requires an active transaction; holds the Account row lock until transaction completion.
    Task<Account?> FindByLoginForUpdateAsync(string login, CancellationToken cancellationToken);
}
