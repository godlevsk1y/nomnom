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
}
