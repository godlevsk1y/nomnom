using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.UnitTests.Models;

public class RecipeTests
{
    [Fact]
    public void Keeps_its_id_and_dish_reference_when_edited()
    {
        var dishId = DishId.Create(Guid.NewGuid()).Value;
        var name = CatalogName.Create("Куриный суп").Value;
        var recipe = Recipe.Create(name, PreparationText.Create("Варить.").Value, dishId, DateTime.UnixEpoch);
        var recipeId = recipe.Id;
        var newName = CatalogName.Create("Куриный бульон").Value;

        recipe.Edit(newName, PreparationText.Create("Нарезать.\nВарить.").Value, DateTime.UnixEpoch.AddMinutes(1));

        recipe.Id.Should().Be(recipeId);
        recipe.DishId.Should().Be(dishId);
        recipe.Name.Should().Be(newName);
        recipe.PreparationText.Value.Should().Be("Нарезать.\nВарить.");
    }
}
