using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.UnitTests.Models;

public class CategoryTests
{
    [Fact]
    public void Creates_a_category_with_an_id_and_name()
    {
        var category = Category.Create(CatalogName.Create("  Супы  ").Value);

        category.Id.Value.Should().NotBeEmpty();
        category.Name.Value.Should().Be("Супы");
    }
}
