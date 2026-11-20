using System.Data.Common;
using AuthService.Contracts.Accounts;
using AuthService.Core.Database;
using CSharpFunctionalExtensions;
using Dapper;
using FluentValidation;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Extensions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace AuthService.Core.Features.Accounts.Queries.ListAccounts;

public sealed partial class ListAccountsHandler(
    IDbConnectionFactory connectionFactory,
    IValidator<ListAccountsQuery> validator,
    ILogger<ListAccountsHandler> logger)
    : IQueryHandler<ListAccountsQuery, Result<AccountPageDto, Error>>
{
    public async Task<Result<AccountPageDto, Error>> Handle(
        ListAccountsQuery query, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(query, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var search = query.Search?.Trim();
        // PostgreSQL text cannot contain a null character.
        if (search?.Contains('\0') is true)
        {
            return new AccountPageDto([], query.Page, query.PageSize, 0);
        }

        var parameters = new
        {
            Pattern = string.IsNullOrEmpty(search) ? null : $"%{search.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_")}%",
            query.Role,
            query.PageSize,
            Offset = (query.Page - 1L) * query.PageSize,
        };

        // The left join returns the count even when the page has no rows.
        const string sql = """
            WITH filtered AS (
                SELECT id, login, first_name, last_name, role, state
                FROM accounts
                WHERE state = 'Active'
                  AND (@Role IS NULL OR role = @Role)
                  AND (@Pattern IS NULL OR first_name ILIKE @Pattern ESCAPE '!'
                                        OR last_name ILIKE @Pattern ESCAPE '!')
            ),
            page AS (
                SELECT id, login, first_name, last_name, role, state
                FROM filtered
                ORDER BY last_name, first_name, id
                LIMIT @PageSize OFFSET @Offset
            )
            SELECT totals.total_count,
                   page.id AS "Id",
                   page.login AS "Login",
                   page.first_name AS "FirstName",
                   page.last_name AS "LastName",
                   page.role AS "Role",
                   page.state AS "State"
            FROM (SELECT count(*) AS total_count FROM filtered) totals
            LEFT JOIN page ON true
            ORDER BY page.last_name, page.first_name, page.id
            """;

        try
        {
            using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(sql, parameters, cancellationToken: cancellationToken);
            long? totalCount = null;
            var accounts = await connection.QueryAsync<long, Guid?, string, string, string, string, string, AccountDto?>(
                command,
                map: (count, id, login, firstName, lastName, role, state) =>
                {
                    totalCount ??= count;

                    if (id is null)
                    {
                        return null;
                    }

                    return new AccountDto(
                        Id: id.Value,
                        Login: login,
                        FirstName: firstName,
                        LastName: lastName,
                        Role: role,
                        State: state);
                },
                splitOn: "Id, Login, FirstName, LastName, Role, State");

            return new AccountPageDto(
                accounts.OfType<AccountDto>().ToArray(),
                query.Page, query.PageSize, totalCount ?? 0);
        }
        catch (Exception exception)
            when (exception is DbException { IsTransient: true } or TimeoutException
                  || exception is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            LogAccountListFailed(exception.GetType().Name);
            return AccountErrors.PersistenceUnavailable();
        }
    }

    [LoggerMessage(LogLevel.Error, "Account list lookup failed ({ExceptionType})")]
    private partial void LogAccountListFailed(string exceptionType);
}
