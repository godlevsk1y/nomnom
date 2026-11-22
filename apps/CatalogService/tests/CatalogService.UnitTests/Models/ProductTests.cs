using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.UnitTests.Models;

public class ProductTests
{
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
}
