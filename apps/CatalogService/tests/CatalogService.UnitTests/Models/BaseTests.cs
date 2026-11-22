using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.UnitTests.Models;

public class BaseTests
{
    [Fact]
    public void Creates_a_base_with_an_id_and_name()
    {
        var basis = Base.Create(CatalogName.Create("Птица").Value);

        basis.Id.Value.Should().NotBeEmpty();
        basis.Name.Value.Should().Be("Птица");
    }
}
