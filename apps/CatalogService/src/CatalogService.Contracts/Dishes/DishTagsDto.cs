namespace CatalogService.Contracts.Dishes;

public sealed record DishTagDto(Guid Id, string Name);

public sealed record DishTagsDto(DishTagDto[] Categories, DishTagDto[] Bases);
