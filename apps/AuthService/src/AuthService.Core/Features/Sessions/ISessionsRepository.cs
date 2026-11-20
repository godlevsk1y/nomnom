using AuthService.Domain.Models;

namespace AuthService.Core.Features.Sessions;

public interface ISessionsRepository
{
    Task AddAsync(Session session, CancellationToken cancellationToken);
}
