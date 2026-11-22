using CatalogService.Domain.Ids;
using CatalogService.Domain.ValueObjects;

namespace CatalogService.Domain.Models;

public sealed record Ingredient(DishId DishId, ProductId ProductId, Grams Weight);
