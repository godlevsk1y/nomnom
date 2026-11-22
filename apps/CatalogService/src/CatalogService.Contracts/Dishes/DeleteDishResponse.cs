namespace CatalogService.Contracts.Dishes;

public sealed record DeleteDishResponse(Guid Id, bool Deleted);
