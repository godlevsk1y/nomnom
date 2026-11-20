using AuthService.Domain.Models;

namespace AuthService.Core.Features.Sessions;

public interface ISessionsRepository
{
    Task AddAsync(Session session, CancellationToken cancellationToken);
    Task DeleteByTokenHashAsync(byte[] tokenHash, CancellationToken cancellationToken);
    // Call within the transaction that holds the target Account lock.
    Task DeleteByAccountIdAsync(Guid accountId, CancellationToken cancellationToken);
}
