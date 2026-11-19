using AuthService.Core.Features.Accounts;
using AuthService.Domain.Models;

namespace AuthService.Infrastructure.Postgres.Repositories;

public class AccountsRepository(AuthServiceDbContext context) : IAccountsRepository
{
    public async Task AddAsync(Account account, CancellationToken cancellationToken) =>
        await context.Accounts.AddAsync(account, cancellationToken);
}
