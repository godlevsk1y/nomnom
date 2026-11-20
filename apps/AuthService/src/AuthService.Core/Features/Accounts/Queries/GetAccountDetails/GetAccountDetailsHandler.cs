using System.Data.Common;
using AuthService.Contracts.Accounts;
using AuthService.Core.Database;
using CSharpFunctionalExtensions;
using Dapper;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace AuthService.Core.Features.Accounts.Queries.GetAccountDetails;

public sealed partial class GetAccountDetailsHandler(
    IDbConnectionFactory connectionFactory,
    ILogger<GetAccountDetailsHandler> logger)
    : IQueryHandler<GetAccountDetailsQuery, Result<AccountDetailsDto, Error>>
{
    public async Task<Result<AccountDetailsDto, Error>> Handle(
        GetAccountDetailsQuery query, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT id AS "Id",
                   login AS "Login",
                   first_name AS "FirstName",
                   last_name AS "LastName",
                   role AS "Role",
                   state AS "State",
                   patronymic AS "Patronymic",
                   birth_date AS "BirthDate",
                   phone_number AS "PhoneNumber",
                   address AS "Address"
            FROM accounts
            WHERE id = @AccountId AND state = 'Active'
            """;

        try
        {
            using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(sql, new { query.AccountId }, cancellationToken: cancellationToken);
            var account = await connection.QuerySingleOrDefaultAsync<AccountDetailsDto>(command);
            return account is null ? AccountErrors.NotFound() : account;
        }
        catch (Exception exception)
            when (exception is DbException { IsTransient: true } or TimeoutException
                  || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogAccountLookupFailed(exception.GetType().Name);
            return AccountErrors.PersistenceUnavailable();
        }
    }

    [LoggerMessage(LogLevel.Error, "Account details lookup failed ({ExceptionType})")]
    private partial void LogAccountLookupFailed(string exceptionType);
}
