using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.Domain.Tests;

public class ProductTests
{
    [Fact]
    public void Normalizes_product_names_while_preserving_case_and_food_state()
    {
        var dryRice = ProductName.Create("  Рис   сухой  ").Value;
        var sameName = ProductName.Create("рис сухой").Value;
        var cookedRice = ProductName.Create("Рис варёный").Value;

        dryRice.Value.Should().Be("Рис сухой");
        dryRice.ComparisonKey.Should().Be(sameName.ComparisonKey);
        cookedRice.ComparisonKey.Should().NotBe(dryRice.ComparisonKey);
        cookedRice.ComparisonKey.Should().NotBe(ProductName.Create("Рис вареный").Value.ComparisonKey);
    }

    [Theory]
    [InlineData("-0.01", "0", "0")]
    [InlineData("0", "100.01", "0")]
    [InlineData("0", "0", "0.001")]
    [InlineData("40.01", "40", "20")]
    public void Rejects_invalid_nutrients(string protein, string fat, string carbohydrates)
    {
        ProductNutrients.Create(Parse(protein), Parse(fat), Parse(carbohydrates)).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Updates_the_name_and_nutrients_of_the_same_product()
    {
        var product = Product.Create(
            ProductName.Create("Рис сухой").Value, ProductNutrients.Create(7m, 1m, 80m).Value);
        var id = product.Id;
        var nutrients = ProductNutrients.Create(8m, 2m, 79m).Value;

        product.Edit(ProductName.Create("Рис белый сухой").Value, nutrients);

        product.Id.Should().Be(id);
        product.Name.Value.Should().Be("Рис белый сухой");
        product.Nutrients.Should().Be(nutrients);
    }

    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
