using AuthService.Core.Features.Accounts;
using AuthService.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Postgres.Repositories;

public class AccountsRepository(AuthServiceDbContext context) : IAccountsRepository
{
    public async Task AddAsync(Account account, CancellationToken cancellationToken) =>
        await context.Accounts.AddAsync(account, cancellationToken);

    public async Task<Account?> FindByLoginForUpdateAsync(string login, CancellationToken cancellationToken)
    {
        var accountId = await context.Database.SqlQuery<Guid>(
                $"""SELECT id AS "Value" FROM accounts WHERE login = {login} FOR UPDATE""")
            .SingleOrDefaultAsync(cancellationToken);

        return accountId == Guid.Empty
            ? null
            : await context.Accounts.SingleAsync(account => account.Id == accountId, cancellationToken);
    }

    public async Task LockActiveAdministratorChangesAsync(CancellationToken cancellationToken)
    {
        // All role changes and deletions share this transaction-level advisory lock.
        const long activeAdministratorLock = 1;
        await context.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock({activeAdministratorLock})", cancellationToken);
    }

    public Task<bool> HasOtherActiveAdministratorAsync(Guid accountId, CancellationToken cancellationToken) =>
        context.Accounts.AnyAsync(account => account.Id != accountId
            && account.State == AccountState.Active && account.Role == AccountRole.Administrator, cancellationToken);

    public async Task<Account?> FindActiveByIdForUpdateAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var lockedAccountId = await context.Database.SqlQuery<Guid?>(
                $"""SELECT id AS "Value" FROM accounts WHERE id = {accountId} AND state = 'Active' FOR UPDATE""")
            .SingleOrDefaultAsync(cancellationToken);

        return lockedAccountId is null
            ? null
            : await context.Accounts.SingleAsync(account => account.Id == accountId, cancellationToken);
    }
}
