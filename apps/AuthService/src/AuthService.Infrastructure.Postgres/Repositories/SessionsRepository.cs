using AuthService.Core.Features.Sessions;
using AuthService.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace AuthService.Infrastructure.Postgres.Repositories;

public class SessionsRepository(AuthServiceDbContext context) : ISessionsRepository
{
    public async Task AddAsync(Session session, CancellationToken cancellationToken) =>
        await context.Sessions.AddAsync(session, cancellationToken);

    public async Task DeleteByTokenHashAsync(byte[] tokenHash, CancellationToken cancellationToken) =>
        await context.Sessions.Where(session => session.TokenHash == tokenHash).ExecuteDeleteAsync(cancellationToken);

    public async Task DeleteByAccountIdAsync(Guid accountId, CancellationToken cancellationToken) =>
        await context.Sessions.Where(session => session.AccountId == accountId).ExecuteDeleteAsync(cancellationToken);
}
