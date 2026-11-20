using AuthService.Core.Features.Sessions;
using AuthService.Domain.Models;

namespace AuthService.Infrastructure.Postgres.Repositories;

public class SessionsRepository(AuthServiceDbContext context) : ISessionsRepository
{
    public async Task AddAsync(Session session, CancellationToken cancellationToken) =>
        await context.Sessions.AddAsync(session, cancellationToken);
}
