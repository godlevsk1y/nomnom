using System.Data.Common;
using AuthService.Contracts.Sessions;
using AuthService.Core.Database;
using CSharpFunctionalExtensions;
using Dapper;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace AuthService.Core.Features.Sessions.Queries.GetCurrentSession;

public partial class GetCurrentSessionHandler(
    IDbConnectionFactory connectionFactory,
    TimeProvider timeProvider,
    ILogger<GetCurrentSessionHandler> logger
) : IQueryHandler<GetCurrentSessionQuery, Result<SessionResponse, Error>>
{
    public async Task<Result<SessionResponse, Error>> Handle(
        GetCurrentSessionQuery query, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT s.id AS "SessionId", 
                   s.expires_at AS "ExpiresAt", 
                   a.id AS "AccountId",
                   a.login AS "Login", 
                   a.first_name AS "FirstName", 
                   a.last_name AS "LastName", 
                   a.role AS "Role"
            FROM sessions s
            JOIN accounts a ON a.id = s.account_id
            WHERE s.token_hash = @TokenHash AND s.expires_at > @Now AND a.state = 'Active'
            """;

        try
        {
            using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var session = await connection.QuerySingleOrDefaultAsync<SessionResponse>(
                new CommandDefinition(
                    sql,
                    new { query.TokenHash, Now = timeProvider.GetUtcNow().UtcDateTime },
                cancellationToken: cancellationToken));

            return session is not null ? session : SessionErrors.Invalid();
        }
        catch (Exception exception)
            when (exception is DbException or TimeoutException
                  || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogSessionLookupFailed(exception);
            return SessionErrors.Unavailable();
        }
    }

    [LoggerMessage(LogLevel.Error, "Session lookup failed")]
    private partial void LogSessionLookupFailed(Exception exception);
}
