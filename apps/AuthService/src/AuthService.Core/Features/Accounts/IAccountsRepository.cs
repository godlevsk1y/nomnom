using AuthService.Domain.Models;

namespace AuthService.Core.Features.Accounts;

public interface IAccountsRepository
{
    Task AddAsync(Account account, CancellationToken cancellationToken);
}
