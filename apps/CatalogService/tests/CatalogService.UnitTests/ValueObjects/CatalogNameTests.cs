using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.UnitTests.ValueObjects;

public class CatalogNameTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("two\nlines")]
    [InlineData("two\u2028lines")]
    public void Rejects_invalid_names(string? name)
    {
        CatalogName.Create(name).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Trims_and_limits_names()
    {
        CatalogName.Create(" " + new string('я', 200) + " ").Value.Value.Should().HaveLength(200);
        CatalogName.Create(new string('я', 201)).IsFailure.Should().BeTrue();
    }
}
