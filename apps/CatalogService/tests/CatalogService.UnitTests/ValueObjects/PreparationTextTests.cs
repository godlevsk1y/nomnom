using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.UnitTests.ValueObjects;

public class PreparationTextTests
{
    [Fact]
    public void Trims_and_limits_preparation_text()
    {
        PreparationText.Create("     ").IsFailure.Should().BeTrue();
        PreparationText.Create("  Cut.\nSimmer.  ").Value.Value.Should().Be("Cut.\nSimmer.");
        PreparationText.Create(" " + new string('я', 20_000) + " ").Value.Value.Should().HaveLength(20_000);
        PreparationText.Create(new string('я', 20_001)).IsFailure.Should().BeTrue();
    }
}
