using System.Data.Common;
using AuthService.Contracts.Accounts;
using AuthService.Core.Database;
using CSharpFunctionalExtensions;
using Dapper;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace AuthService.Core.Features.Accounts.Queries.GetAccountName;

public sealed partial class GetAccountNameHandler(
    IDbConnectionFactory connectionFactory, ILogger<GetAccountNameHandler> logger)
    : IQueryHandler<GetAccountNameQuery, Result<AccountNameDto, Error>>
{
    public async Task<Result<AccountNameDto, Error>> Handle(
        GetAccountNameQuery query, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT id, state,
                   CASE WHEN state = 'Active' THEN first_name || ' ' || last_name END AS DisplayName
            FROM accounts
            WHERE id = @AccountId
            """;

        try
        {
            using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(sql, new { query.AccountId }, cancellationToken: cancellationToken);
            var account = await connection.QuerySingleOrDefaultAsync<AccountNameDto>(command);
            return account ?? new AccountNameDto(query.AccountId, "Missing", null);
        }
        catch (Exception exception)
            when (exception is DbException { IsTransient: true } or TimeoutException
                  || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogLookupFailed(exception.GetType().Name);
            return AccountErrors.PersistenceUnavailable();
        }
    }

    [LoggerMessage(LogLevel.Error, "Account name lookup failed ({ExceptionType})")]
    private partial void LogLookupFailed(string exceptionType);
}
