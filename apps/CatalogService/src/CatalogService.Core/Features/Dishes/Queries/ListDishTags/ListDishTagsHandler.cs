using System.Data.Common;
using CatalogService.Contracts.Dishes;
using CatalogService.Core.Database;
using CSharpFunctionalExtensions;
using Dapper;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace CatalogService.Core.Features.Dishes.Queries.ListDishTags;

public sealed partial class ListDishTagsHandler(IDbConnectionFactory connectionFactory, ILogger<ListDishTagsHandler> logger)
    : IQueryHandler<ListDishTagsQuery, Result<DishTagsDto, Error>>
{
    public async Task<Result<DishTagsDto, Error>> Handle(ListDishTagsQuery query, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT id, name FROM categories ORDER BY id;
            SELECT id, name FROM bases ORDER BY id;
            """;

        try
        {
            using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(sql, cancellationToken: cancellationToken);
            using var rows = await connection.QueryMultipleAsync(command);
            var categories = await rows.ReadAsync<DishTagDto>();
            var bases = await rows.ReadAsync<DishTagDto>();
            return new DishTagsDto(categories.ToArray(), bases.ToArray());
        }
        catch (Exception exception)
            when (exception is DbException { IsTransient: true } or TimeoutException)
        {
            LogListFailed(exception.GetType().Name);
            return DishErrors.PersistenceUnavailable();
        }
    }

    [LoggerMessage(LogLevel.Error, "Dish tag list lookup failed ({ExceptionType})")]
    private partial void LogListFailed(string exceptionType);
}
