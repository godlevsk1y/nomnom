using System.Numerics;
using CatalogService.Domain.ValueObjects;

namespace CatalogService.Domain.Models;

public sealed record DishNutrition
{
    public NutritionalValue WholeDish { get; }
    public NutritionalValue Per100Grams { get; }

    private DishNutrition(NutritionalValue wholeDish, NutritionalValue per100Grams)
    {
        WholeDish = wholeDish;
        Per100Grams = per100Grams;
    }

    public static DishNutrition Calculate(
        IEnumerable<(ProductNutrients Nutrients, Grams Weight)> ingredients,
        Grams yield)
    {
        BigInteger protein = 0;
        BigInteger fat = 0;
        BigInteger carbohydrates = 0;

        foreach (var (nutrients, weight) in ingredients)
        {
            var weightInHundredths = ToHundredths(weight.Value);
            protein += ToHundredths(nutrients.Protein) * weightInHundredths;
            fat += ToHundredths(nutrients.Fat) * weightInHundredths;
            carbohydrates += ToHundredths(nutrients.Carbohydrates) * weightInHundredths;
        }

        var kilocalories = 4 * protein + 9 * fat + 4 * carbohydrates;

        // The totals are in millionths. For 100 g, also multiply by 100 divided by the yield in grams.
        return new DishNutrition(
            ToNutritionalValue(protein, fat, carbohydrates, kilocalories, 1_000_000),
            ToNutritionalValue(protein, fat, carbohydrates, kilocalories, 100 * ToHundredths(yield.Value)));
    }

    private static BigInteger ToHundredths(decimal value)
    {
        var whole = decimal.Truncate(value);
        return new BigInteger(whole) * 100 + (int)((value - whole) * 100m);
    }

    private static NutritionalValue ToNutritionalValue(
        BigInteger protein, BigInteger fat, BigInteger carbohydrates, BigInteger kilocalories, BigInteger divisor) =>
        new(new NutritionAmount(protein, divisor), new NutritionAmount(fat, divisor),
            new NutritionAmount(carbohydrates, divisor), new NutritionAmount(kilocalories, divisor));
}
