namespace Shared.IntegrationEvents.Catalog.Events;

public record DishDeleted(Guid DishId, DateTime OccuredAt);