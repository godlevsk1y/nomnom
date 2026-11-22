namespace CatalogService.Contracts.Dishes;

public record DishDto(
    Guid Id, string Name, Guid CategoryId, Guid BaseId, decimal YieldGrams, Guid? PhotoId,
    Guid? AuthorId, Guid? LastEditorId, DateTime? ModifiedAt);
