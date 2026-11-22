using System.Data.Common;
using CatalogService.Contracts.Dishes;
using CatalogService.Core.Database;
using CSharpFunctionalExtensions;
using Dapper;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace CatalogService.Core.Features.Dishes.Queries.ListDishes;

public sealed partial class ListDishesHandler(IDbConnectionFactory connectionFactory, ILogger<ListDishesHandler> logger)
    : IQueryHandler<ListDishesQuery, Result<DishDto[], Error>>
{
    public async Task<Result<DishDto[], Error>> Handle(ListDishesQuery query, CancellationToken cancellationToken)
    {
        var search = query.Search?.Trim();
        if (search?.Contains('\0') is true)
        {
            return Array.Empty<DishDto>();
        }

        var pattern = string.IsNullOrEmpty(search) ? "%"
            : $"%{search.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_")}%";

        const string sql = """
            SELECT id, name, category_id AS CategoryId, base_id AS BaseId, yield_grams AS YieldGrams,
                   photo_id AS PhotoId, author_id AS AuthorId, last_editor_id AS LastEditorId, modified_at AS ModifiedAt
            FROM dishes
            WHERE deleted_at IS NULL AND name COLLATE pg_c_utf8 ILIKE @Pattern ESCAPE '!'
              AND (cardinality(@CategoryIds) = 0 OR category_id = ANY(@CategoryIds))
            ORDER BY lower(name COLLATE pg_c_utf8) COLLATE "C", creation_order
            """;

        try
        {
            using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(sql, new { Pattern = pattern, query.CategoryIds },
                cancellationToken: cancellationToken);
            var dishes = await connection.QueryAsync<DishDto>(command);
            return dishes.ToArray();
        }
        catch (Exception exception)
            when (exception is DbException { IsTransient: true } or TimeoutException)
        {
            LogListFailed(exception.GetType().Name);
            return DishErrors.PersistenceUnavailable();
        }
    }

    [LoggerMessage(LogLevel.Error, "Dish list lookup failed ({ExceptionType})")]
    private partial void LogListFailed(string exceptionType);
}
