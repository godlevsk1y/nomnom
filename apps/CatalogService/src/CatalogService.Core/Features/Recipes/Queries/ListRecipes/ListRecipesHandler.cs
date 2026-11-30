using System.Data.Common;
using CatalogService.Contracts.Recipes;
using CatalogService.Core.Database;
using CSharpFunctionalExtensions;
using Dapper;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace CatalogService.Core.Features.Recipes.Queries.ListRecipes;

public sealed partial class ListRecipesHandler(IDbConnectionFactory connectionFactory, ILogger<ListRecipesHandler> logger)
    : IQueryHandler<ListRecipesQuery, Result<RecipeListItemDto[], Error>>
{
    public async Task<Result<RecipeListItemDto[], Error>> Handle(ListRecipesQuery query, CancellationToken cancellationToken)
    {
        var pattern = CatalogNameSearch.LiteralSubstringPattern(query.Search);
        if (pattern is null)
        {
            return Array.Empty<RecipeListItemDto>();
        }

        const string sql = """
            SELECT r.id, r.name, r.dish_id, d.name AS dish_name, r.modified_at
            FROM recipes r
            JOIN dishes d ON d.id = r.dish_id
            WHERE r.deleted_at IS NULL AND d.deleted_at IS NULL
              AND r.name COLLATE pg_c_utf8 ILIKE @Pattern ESCAPE '!'
            ORDER BY lower(r.name COLLATE pg_c_utf8) COLLATE "C", r.id
            """;

        try
        {
            using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(sql, new { Pattern = pattern }, cancellationToken: cancellationToken);
            var recipes = await connection.QueryAsync<RecipeListItemDto>(command);
            return recipes.ToArray();
        }
        catch (Exception exception)
            when (exception is DbException { IsTransient: true } or TimeoutException)
        {
            LogListFailed(exception.GetType().Name);
            return RecipeErrors.PersistenceUnavailable();
        }
    }

    [LoggerMessage(LogLevel.Error, "Recipe list lookup failed ({ExceptionType})")]
    private partial void LogListFailed(string exceptionType);
}
