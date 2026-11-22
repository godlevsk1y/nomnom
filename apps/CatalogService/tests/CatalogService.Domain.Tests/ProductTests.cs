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
    public void Updates_the_current_product_and_clears_account_references()
    {
        var author = Guid.NewGuid();
        var editor = Guid.NewGuid();
        var createdAt = DateTimeOffset.UnixEpoch;
        var modifiedAt = createdAt.AddHours(1);
        var product = Product.Create(
            ProductName.Create("Рис сухой").Value, ProductNutrients.Create(7m, 1m, 80m).Value, author, createdAt).Value;
        var id = product.Id;
        product.State.LastEditorId.Should().Be(author);
        product.State.LastModifiedAt.Should().Be(createdAt);

        var result = product.Edit(
            ProductName.Create("Рис белый сухой").Value, ProductNutrients.Create(8m, 1m, 80m).Value, editor, modifiedAt);

        result.IsSuccess.Should().BeTrue();
        product.Id.Should().Be(id);
        product.Name.Value.Should().Be("Рис белый сухой");
        product.Nutrients.Protein.Should().Be(8m);
        product.State.AuthorId.Should().Be(author);
        product.State.LastEditorId.Should().Be(editor);
        product.State.LastModifiedAt.Should().Be(modifiedAt);

        product.ClearAccountReferences(author);

        product.State.AuthorId.Should().BeNull();
        product.State.LastEditorId.Should().Be(editor);

        product.ClearAccountReferences(editor);

        product.State.LastEditorId.Should().BeNull();
        product.State.LastModifiedAt.Should().Be(modifiedAt);
        product.Id.Should().Be(id);
    }

    private static decimal Parse(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
