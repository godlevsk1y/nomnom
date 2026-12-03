namespace Shared.IntegrationEvents.Catalog.Events;

public record DishDeleted(Guid DishId, Guid PhotoId, DateTime OccuredAt);