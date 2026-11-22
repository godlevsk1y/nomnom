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
        var accountId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var product = Product.Create(
            ProductName.Create("Рис сухой").Value, ProductNutrients.Create(7m, 1m, 80m).Value, accountId, now);
        var id = product.Id;
        var nutrients = ProductNutrients.Create(8m, 2m, 79m).Value;

        product.Edit(ProductName.Create("Рис белый сухой").Value, nutrients, accountId, now.AddMinutes(1));

        product.Id.Should().Be(id);
        product.Name.Value.Should().Be("Рис белый сухой");
        product.Nutrients.Should().Be(nutrients);
    }
}
