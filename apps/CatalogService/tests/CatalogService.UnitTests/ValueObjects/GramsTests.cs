using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.UnitTests.ValueObjects;

public class GramsTests
{
    [Fact]
    public void Requires_positive_grams_with_at_most_two_decimal_places()
    {
        Grams.Create(0m).IsFailure.Should().BeTrue();
        Grams.Create(-0.01m).IsFailure.Should().BeTrue();
        Grams.Create(1.001m).IsFailure.Should().BeTrue();
        Grams.Create(0.01m).Value.Value.Should().Be(0.01m);
        Grams.Create(decimal.MaxValue).IsSuccess.Should().BeTrue();
    }
}
