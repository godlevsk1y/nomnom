using System.Data.Common;
using CatalogService.Contracts.Dishes;
using CatalogService.Core.Database;
using CSharpFunctionalExtensions;
using Dapper;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace CatalogService.Core.Features.Dishes.Queries.GetDishDetails;

public sealed partial class GetDishDetailsHandler(
    IDbConnectionFactory connectionFactory, ILogger<GetDishDetailsHandler> logger)
    : IQueryHandler<GetDishDetailsQuery, Result<DishDetailsDto, Error>>
{
    public async Task<Result<DishDetailsDto, Error>> Handle(GetDishDetailsQuery query, CancellationToken cancellationToken)
    {
        // A single PostgreSQL statement reads the dish and all nutrition inputs from one snapshot.
        const string sql = """
            SELECT d.id, d.name, d.category_id, d.base_id, d.yield_grams,
                   d.photo_id, d.author_id, d.last_editor_id, d.modified_at,
                   i.product_id, p.name, i.weight_grams,
                   p.protein, p.fat, p.carbohydrates
            FROM dishes d
            LEFT JOIN ingredients i ON i.dish_id = d.id
            LEFT JOIN products p ON p.id = i.product_id
            WHERE d.id = @DishId AND d.deleted_at IS NULL
            ORDER BY i.product_id
            """;

        try
        {
            using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(sql, new { query.DishId }, cancellationToken: cancellationToken);
            var rows = (await connection.QueryAsync<DishDto, DishIngredientRow?, (DishDto Dish, DishIngredientRow? Ingredient)>(
                command, (dish, ingredient) => (dish, ingredient), splitOn: "product_id")).ToArray();
            if (rows.Length == 0)
            {
                return DishErrors.NotFound();
            }

            var dish = rows[0].Dish;
            var ingredients = rows.Select(row => row.Ingredient).OfType<DishIngredientRow>().ToArray();
            var nutrition = DishNutritionCalculator.Calculate(ingredients, dish.YieldGrams);

            return new DishDetailsDto(dish.Id, dish.Name, dish.CategoryId, dish.BaseId, dish.YieldGrams, dish.PhotoId,
                dish.AuthorId, dish.LastEditorId, dish.ModifiedAt,
                ingredients.Select(ingredient => new IngredientDto(
                    ingredient.ProductId, ingredient.Name, ingredient.WeightGrams)).ToArray(),
                nutrition, nutrition is null ? "Не удалось рассчитать пищевую ценность блюда." : null);
        }
        catch (Exception exception)
            when (exception is DbException { IsTransient: true } or TimeoutException)
        {
            LogLookupFailed(exception.GetType().Name);
            return DishErrors.PersistenceUnavailable();
        }
    }

    [LoggerMessage(LogLevel.Error, "Dish details lookup failed ({ExceptionType})")]
    private partial void LogLookupFailed(string exceptionType);
}

internal sealed record DishIngredientRow(Guid ProductId, string? Name, decimal WeightGrams,
    decimal? Protein, decimal? Fat, decimal? Carbohydrates);
