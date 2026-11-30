using System.Data.Common;
using CatalogService.Contracts.Dishes;
using CatalogService.Contracts.Recipes;
using CatalogService.Core.Database;
using CSharpFunctionalExtensions;
using Dapper;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace CatalogService.Core.Features.Recipes.Queries.GetRecipeDetails;

public sealed partial class GetRecipeDetailsHandler(
    IDbConnectionFactory connectionFactory, ILogger<GetRecipeDetailsHandler> logger)
    : IQueryHandler<GetRecipeDetailsQuery, Result<RecipeDetailsDto, Error>>
{
    public async Task<Result<RecipeDetailsDto, Error>> Handle(
        GetRecipeDetailsQuery query, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT r.id, r.name, r.preparation_text, r.dish_id, r.modified_at,
                   d.name AS dish_name, d.yield_grams,
                   i.product_id, p.name AS product_name, i.weight_grams
            FROM recipes r
            JOIN dishes d ON d.id = r.dish_id
            LEFT JOIN ingredients i ON i.dish_id = d.id
            LEFT JOIN products p ON p.id = i.product_id
            WHERE r.id = @RecipeId AND r.deleted_at IS NULL AND d.deleted_at IS NULL
            ORDER BY i.product_id
            """;

        try
        {
            using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(sql, new { query.RecipeId }, cancellationToken: cancellationToken);
            var rows = (await connection.QueryAsync<RecipeRow, IngredientDto?, (RecipeRow Recipe, IngredientDto? Ingredient)>(
                command, (recipe, ingredient) => (recipe, ingredient), splitOn: "product_id")).ToArray();
            if (rows.Length == 0)
            {
                return RecipeErrors.NotFound();
            }

            var recipe = rows[0].Recipe;
            var ingredients = rows.Select(row => row.Ingredient).OfType<IngredientDto>().ToArray();
            return new RecipeDetailsDto(recipe.Id, recipe.Name, recipe.PreparationText, recipe.DishId,
                recipe.ModifiedAt, recipe.DishName, recipe.YieldGrams, ingredients);
        }
        catch (Exception exception)
            when (exception is DbException { IsTransient: true } or TimeoutException)
        {
            LogLookupFailed(exception.GetType().Name);
            return RecipeErrors.PersistenceUnavailable();
        }
    }

    private sealed record RecipeRow(Guid Id, string Name, string PreparationText, Guid DishId,
        DateTime? ModifiedAt, string DishName, decimal YieldGrams);

    [LoggerMessage(LogLevel.Error, "Recipe details lookup failed ({ExceptionType})")]
    private partial void LogLookupFailed(string exceptionType);
}
