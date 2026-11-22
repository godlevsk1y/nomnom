using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using FluentAssertions;
using Xunit;

namespace CatalogService.UnitTests.Models;

public class DishTests
{
    [Fact]
    public void References_the_category_and_base_by_id()
    {
        var categoryId = CategoryId.Create(Guid.NewGuid()).Value;
        var baseId = BaseId.Create(Guid.NewGuid()).Value;
        var yield = Grams.Create(450.25m).Value;

        var dish = Dish.Create(CatalogName.Create("Куриный суп").Value, categoryId, baseId, yield, Guid.NewGuid(), DateTime.UtcNow);

        dish.CategoryId.Should().Be(categoryId);
        dish.BaseId.Should().Be(baseId);
        dish.Yield.Should().Be(yield);
        dish.PhotoId.Should().BeNull();
    }

    [Fact]
    public void Edits_the_dish_without_changing_its_id()
    {
        var categoryId = CategoryId.Create(Guid.NewGuid()).Value;
        var baseId = BaseId.Create(Guid.NewGuid()).Value;
        var dish = Dish.Create(CatalogName.Create("Куриный суп").Value, categoryId, baseId,
            Grams.Create(450.25m).Value, Guid.NewGuid(), DateTime.UtcNow);
        var dishId = dish.Id;
        var newCategoryId = CategoryId.Create(Guid.NewGuid()).Value;
        var newBaseId = BaseId.Create(Guid.NewGuid()).Value;
        var photoId = PhotoId.Create(Guid.NewGuid()).Value;
        var newName = CatalogName.Create("Овощной бульон").Value;

        dish.Edit(newName, newCategoryId, newBaseId, Grams.Create(500m).Value, Guid.NewGuid(), DateTime.UtcNow, photoId);

        dish.Id.Should().Be(dishId);
        dish.Name.Should().Be(newName);
        dish.CategoryId.Should().Be(newCategoryId);
        dish.BaseId.Should().Be(newBaseId);
        dish.Yield.Value.Should().Be(500m);
        dish.PhotoId.Should().Be(photoId);
    }
}
