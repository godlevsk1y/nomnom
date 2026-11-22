using System.Numerics;
using CatalogService.Contracts.Dishes;

namespace CatalogService.Core.Features.Dishes.Queries.GetDishDetails;

internal static class DishNutritionCalculator
{
    internal static DishNutritionDto? Calculate(DishIngredientRow[] ingredients, decimal yieldGrams)
    {
        if (ingredients.Length == 0 || yieldGrams < 0.01m)
        {
            return null;
        }

        BigInteger protein = 0, fat = 0, carbohydrates = 0;
        foreach (var ingredient in ingredients)
        {
            if (ingredient.Protein is not { } productProtein || ingredient.Fat is not { } productFat ||
                ingredient.Carbohydrates is not { } productCarbohydrates || ingredient.WeightGrams <= 0m)
            {
                return null;
            }

            // The inputs use hundredths. Dividing their product by 100 yields millionths.
            var weight = ToHundredths(ingredient.WeightGrams);
            protein += ToHundredths(productProtein) * weight;
            fat += ToHundredths(productFat) * weight;
            carbohydrates += ToHundredths(productCarbohydrates) * weight;
        }

        var calories = 4 * protein + 9 * fat + 4 * carbohydrates;
        try
        {
            // The total needs a factor of 10,000 to convert millionths to hundredths.
            // The per-100-g factors cancel out when yield is also expressed in hundredths.
            return new DishNutritionDto(
                RoundNutrition(protein, fat, carbohydrates, calories, divisor: 10_000),
                RoundNutrition(protein, fat, carbohydrates, calories, divisor: ToHundredths(yieldGrams)));
        }
        catch (OverflowException)
        {
            return null;
        }
    }

    private static BigInteger ToHundredths(decimal value)
    {
        var whole = decimal.Truncate(value);
        return new BigInteger(whole) * 100 + new BigInteger((value - whole) * 100m);
    }

    private static NutritionValuesDto RoundNutrition(
        BigInteger protein, BigInteger fat, BigInteger carbohydrates, BigInteger calories, BigInteger divisor) =>
        new(Round(protein, divisor), Round(fat, divisor), Round(carbohydrates, divisor), Round(calories, divisor));

    private static decimal Round(BigInteger value, BigInteger divisor)
    {
        var hundredths = BigInteger.DivRem(value, divisor, out var remainder);
        if (2 * remainder >= divisor)
        {
            hundredths++;
        }

        var whole = BigInteger.DivRem(hundredths, 100, out var fraction);
        var result = (decimal)whole + (decimal)fraction / 100m;
        if (ToHundredths(result) != hundredths)
        {
            throw new OverflowException();
        }

        return result;
    }
}
