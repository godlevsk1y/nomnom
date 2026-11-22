using System.Net;
using CatalogService.Contracts.Dishes;
using CatalogService.Contracts.Products;
using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using CatalogService.Infrastructure.Postgres;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using static CatalogService.IntegrationTests.Products.ProductResponses;

namespace CatalogService.IntegrationTests.Dishes;

internal static class DishResponses
{
    internal static SaveDishRequest DishRequest(Guid productId, Guid? photoId = null) =>
        new("Рисовая каша", Guid.Parse("cc91a100-90c3-4f23-8e01-000000000001"),
            Guid.Parse("cc91a100-90c3-4f23-8e02-000000000007"), 120.25m, photoId, [new(productId, 30m)]);

    internal static async Task<ProductDto> SeedProductAsync(CatalogServiceTestWebFactory factory, string name,
        decimal protein = 7.1m, bool deleted = false)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogServiceDbContext>();
        var product = Product.Create(ProductName.Create(name).Value, ProductNutrients.Create(protein, 0m, 0m).Value);
        if (deleted)
        {
            product.SoftDelete(factory.Clock.UtcNow.UtcDateTime);
        }

        database.Products.Add(product);
        await database.SaveChangesAsync(Cancellation);
        return new ProductDto(product.Id.Value, product.Name.Value, protein, 0m, 0m);
    }

    internal static async Task<DishDto> SeedDishAsync(CatalogServiceTestWebFactory factory, SaveDishRequest request)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<CatalogServiceDbContext>();
        var dish = Dish.Create(CatalogName.Create(request.Name).Value, CategoryId.Create(request.CategoryId).Value,
            BaseId.Create(request.BaseId).Value, Grams.Create(request.YieldGrams).Value, Guid.NewGuid(),
            factory.Clock.UtcNow.UtcDateTime, request.PhotoId is { } photoId ? PhotoId.Create(photoId).Value : null);
        database.Dishes.Add(dish);
        database.Ingredients.AddRange(request.Ingredients!.Select(ingredient =>
            new Ingredient(dish.Id, ProductId.Create(ingredient!.ProductId).Value, Grams.Create(ingredient.WeightGrams).Value)));
        await database.SaveChangesAsync(Cancellation);
        return new DishDto(dish.Id.Value, dish.Name.Value, dish.CategoryId.Value, dish.BaseId.Value,
            dish.Yield.Value, dish.PhotoId?.Value, dish.AuthorId, dish.LastEditorId, dish.ModifiedAt);
    }

    internal static async Task<DishDetailsDto> GetDishAsync(HttpClient client, Guid dishId)
    {
        using var response = await client.GetAsync($"/dishes/{dishId}", Cancellation);
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await ReadAsync<DishDetailsDto>(response);
    }
}
