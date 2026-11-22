using System.Numerics;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.Domain.Tests;

public class DishNutritionTests
{
    public static TheoryData<decimal, decimal, int, decimal, decimal, decimal, decimal, decimal> DocumentedExamples => new()
    {
        { 49.00m, 0.01m, 1, 3.00m, 0.00m, 0.02m, 0.16m, 0.65m },
        { 49.00m, 0.01m, 2, 1.00m, 0.01m, 0.04m, 0.98m, 3.92m },
        {  1.25m, 0.10m, 1, 1.00m, 0.00m, 0.01m, 0.13m, 0.50m },
        {  0.01m, 0.01m, 1, 0.01m, 0.00m, 0.00m, 0.01m, 0.04m },
        { 100.00m, 100m, 1, 50.0m, 100.0m, 400m, 200m, 800m },
    };

    [Theory]
    [MemberData(nameof(DocumentedExamples))]
    public void Calculates_documented_examples(
        decimal protein,
        decimal weight,
        int count,
        decimal yield,
        decimal totalProtein,
        decimal totalCalories,
        decimal proteinPer100Grams,
        decimal caloriesPer100Grams)
    {
        var ingredient = (ProductNutrients.Create(protein, 0m, 0m).Value, Grams.Create(weight).Value);

        var result = DishNutrition.Calculate(Enumerable.Repeat(ingredient, count), Grams.Create(yield).Value);

        result.WholeDish.Protein.RoundToHundredths().Value.Should().Be(totalProtein);
        result.WholeDish.Kilocalories.RoundToHundredths().Value.Should().Be(totalCalories);
        result.Per100Grams.Protein.RoundToHundredths().Value.Should().Be(proteinPer100Grams);
        result.Per100Grams.Kilocalories.RoundToHundredths().Value.Should().Be(caloriesPer100Grams);
    }

    [Fact]
    public void Keeps_unrounded_values_and_uses_all_three_nutrients()
    {
        var ingredients = new[]
        {
            (ProductNutrients.Create(49m, 2m, 1m).Value, Grams.Create(0.01m).Value),
            (ProductNutrients.Create(1m, 3m, 4m).Value, Grams.Create(0.02m).Value),
        };

        var result = DishNutrition.Calculate(ingredients, Grams.Create(0.02m).Value);

        AssertExact(result.WholeDish.Protein, 51, 10_000);
        AssertExact(result.WholeDish.Fat, 1, 1_250);
        AssertExact(result.WholeDish.Carbohydrates, 9, 10_000);
        AssertExact(result.WholeDish.Kilocalories, 39, 1_250);
        AssertExact(result.Per100Grams.Protein, 51, 2);
        AssertExact(result.Per100Grams.Fat, 4, 1);
        AssertExact(result.Per100Grams.Carbohydrates, 9, 2);
        AssertExact(result.Per100Grams.Kilocalories, 156, 1);
    }

    [Fact]
    public void Reports_when_rounded_nutrition_cannot_fit_in_decimal()
    {
        var ingredient = (ProductNutrients.Create(0m, 100m, 0m).Value, Grams.Create(decimal.MaxValue).Value);

        var result = DishNutrition.Calculate([ingredient], Grams.Create(100m).Value);

        var rounded = result.WholeDish.Kilocalories.RoundToHundredths();

        rounded.IsFailure.Should().BeTrue();
        rounded.Error.Messages.Should().ContainSingle(message => message.Code == "dish.nutrition.overflow");
    }

    [Fact]
    public void Preserves_small_contributions_regardless_of_ingredient_order()
    {
        var largeIngredient = (ProductNutrients.Create(100m, 0m, 0m).Value,
            Grams.Create(100_000_000_000_000_000_000_000_000m).Value);
        var smallIngredient = (ProductNutrients.Create(49m, 0m, 0m).Value, Grams.Create(0.01m).Value);
        var yield = Grams.Create(100m).Value;

        var largeFirst = DishNutrition.Calculate([largeIngredient, smallIngredient, smallIngredient], yield);
        var largeLast = DishNutrition.Calculate([smallIngredient, smallIngredient, largeIngredient], yield);

        largeFirst.Should().Be(largeLast);
        largeFirst.WholeDish.Protein.RoundToHundredths().Value.Should().Be(100_000_000_000_000_000_000_000_000.01m);
    }

    [Fact]
    public void Rounds_to_hundredths_directly_from_the_exact_total()
    {
        const decimal largeWeight = 10_000_000_000_000_000_000_000_000m;
        var largeIngredient = (ProductNutrients.Create(100m, 0m, 0m).Value, Grams.Create(largeWeight).Value);
        var smallIngredient = (ProductNutrients.Create(49m, 0m, 0m).Value, Grams.Create(0.01m).Value);

        var result = DishNutrition.Calculate([largeIngredient, smallIngredient], Grams.Create(100m).Value);

        result.WholeDish.Protein.RoundToHundredths().Value.Should().Be(largeWeight);
        result.Per100Grams.Protein.RoundToHundredths().Value.Should().Be(largeWeight);
    }

    private static void AssertExact(NutritionAmount amount, BigInteger numerator, BigInteger denominator)
    {
        amount.Numerator.Should().Be(numerator);
        amount.Denominator.Should().Be(denominator);
    }
}
