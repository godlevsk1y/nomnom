using AuthService.Core.Features.Accounts;
using AuthService.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Postgres.Repositories;

public class AccountsRepository(AuthServiceDbContext context) : IAccountsRepository
{
    public async Task AddAsync(Account account, CancellationToken cancellationToken) =>
        await context.Accounts.AddAsync(account, cancellationToken);

    // The aliases match the property paths EF uses for complex properties.
    public Task<Account?> FindByLoginForUpdateAsync(string login, CancellationToken cancellationToken) =>
        context.Accounts
            .FromSql($"""
                SELECT id, login AS "Login_Value", first_name AS "Name_FirstName", last_name AS "Name_LastName",
                       password_hash, role, state
                FROM accounts
                WHERE login = {login}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(cancellationToken);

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
        context.Accounts
            .FromSql($"""
                SELECT id, login AS "Login_Value", first_name AS "Name_FirstName", last_name AS "Name_LastName",
                       password_hash, role, state
                FROM accounts
                WHERE id = {accountId} AND state = 'Active'
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(cancellationToken);
}
