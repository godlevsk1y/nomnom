using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.UnitTests.ValueObjects;

public class ProductNameTests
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
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("two\nlines")]
    [InlineData("two\u2028lines")]
    public void Rejects_invalid_names(string? name)
    {
        ProductName.Create(name).IsFailure.Should().BeTrue();
    }
}
