using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.UnitTests.ValueObjects;

public class ProductNutrientsTests
{
    [Theory]
    [InlineData("-0.01", "0", "0")]
    [InlineData("0", "100.01", "0")]
    [InlineData("0", "0", "0.001")]
    [InlineData("40.01", "40", "20")]
    public void Rejects_invalid_nutrients(string protein, string fat, string carbohydrates)
    {
        ProductNutrients.Create(Parse(protein), Parse(fat), Parse(carbohydrates)).IsFailure.Should().BeTrue();
    }

    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
