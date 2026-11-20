using AuthService.Core.Features.Accounts;
using AuthService.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Postgres.Repositories;

public class AccountsRepository(AuthServiceDbContext context) : IAccountsRepository
{
    // EF uses property paths as column aliases when it composes over a query with complex properties.
    private const string AccountColumns = """
        SELECT id, login AS "Login_Value", first_name AS "Name_FirstName", last_name AS "Name_LastName",
               password_hash, role, state
        FROM accounts
        """;

    public async Task AddAsync(Account account, CancellationToken cancellationToken) =>
        await context.Accounts.AddAsync(account, cancellationToken);

    public Task<Account?> FindByLoginForUpdateAsync(string login, CancellationToken cancellationToken) =>
        context.Accounts
            .FromSqlRaw(AccountColumns + " WHERE login = {0} FOR UPDATE", login)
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
            .FromSqlRaw(AccountColumns + " WHERE id = {0} AND state = 'Active' FOR UPDATE", accountId)
            .SingleOrDefaultAsync(cancellationToken);
}
