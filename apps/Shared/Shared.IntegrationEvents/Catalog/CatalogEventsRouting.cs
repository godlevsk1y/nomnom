namespace Shared.IntegrationEvents.Catalog;

public static class CatalogEventsRouting
{
    public const string Exchange = "catalog.events";

    public static class RoutingKeys
    {
        public const string DishDeleted = "dish.deleted";
    }
}