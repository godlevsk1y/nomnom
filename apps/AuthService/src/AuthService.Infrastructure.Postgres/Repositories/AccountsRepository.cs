using AuthService.Core.Features.Accounts;
using AuthService.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Postgres.Repositories;

public class AccountsRepository(AuthServiceDbContext context) : IAccountsRepository
{
    public async Task AddAsync(Account account, CancellationToken cancellationToken) =>
        await context.Accounts.AddAsync(account, cancellationToken);

    public Task<Account?> FindByLoginForUpdateAsync(string login, CancellationToken cancellationToken) =>
        FindLockedAccountAsync($"""
            SELECT id
            FROM accounts
            WHERE login = {login}
            FOR UPDATE
            """, cancellationToken);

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

    public Task<Account?> FindActiveByIdForUpdateAsync(Guid accountId, CancellationToken cancellationToken) =>
        FindLockedAccountAsync($"""
            SELECT id
            FROM accounts
            WHERE id = {accountId} AND state = 'Active'
            FOR UPDATE
            """, cancellationToken);

    private async Task<Account?> FindLockedAccountAsync(FormattableString sql, CancellationToken cancellationToken)
    {
        // Read the locked Account through EF's table mappings in the same transaction.
        var id = await context.Database.SqlQuery<Guid?>(sql)
            .AsAsyncEnumerable()
            .SingleOrDefaultAsync(cancellationToken);

        return id is { } accountId
            ? await context.Accounts.FindAsync([accountId], cancellationToken)
            : null;
    }
}
