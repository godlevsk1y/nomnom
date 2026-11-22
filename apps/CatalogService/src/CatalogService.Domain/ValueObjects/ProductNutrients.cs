using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.ValueObjects;

public sealed record ProductNutrients
{
    public decimal Protein { get; }
    public decimal Fat { get; }
    public decimal Carbohydrates { get; }

    private ProductNutrients(decimal protein, decimal fat, decimal carbohydrates)
    {
        Protein = protein;
        Fat = fat;
        Carbohydrates = carbohydrates;
    }

    public static Result<ProductNutrients, Error> Create(decimal protein, decimal fat, decimal carbohydrates)
    {
        if (!IsValidAmount(protein) || !IsValidAmount(fat) || !IsValidAmount(carbohydrates))
        {
            return Error.Validation(new ErrorMessage("product.nutrients.invalid",
                "Укажите массу каждого нутриента от 0 до 100 г с точностью до сотых грамма."));
        }

        if (protein + fat + carbohydrates > 100m)
        {
            return Error.Validation(new ErrorMessage("product.nutrients.total_exceeded",
                "Сумма белков, жиров и углеводов не должна превышать 100 г на 100 г продукта."));
        }

        return new ProductNutrients(protein, fat, carbohydrates);
    }

    private static bool IsValidAmount(decimal value) => value is >= 0 and <= 100 && decimal.Round(value, 2) == value;
}
