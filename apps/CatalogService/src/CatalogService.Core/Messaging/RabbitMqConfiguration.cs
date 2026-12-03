using Shared.IntegrationEvents.Catalog;
using Shared.IntegrationEvents.Catalog.Events;
using Wolverine;
using Wolverine.RabbitMQ;

namespace CatalogService.Core.Messaging;

public static class RabbitMqConfiguration
{
    public static void ConfigureRabbitMq(this WolverineOptions opts, string connectionString)
    {
        opts.UseRabbitMq(new Uri(connectionString))
            .AutoProvision()
            .EnableWolverineControlQueues()
            .UseQuorumQueues()
            .DeclareExchange(CatalogEventsRouting.Exchange, exchange =>
            {
                exchange.ExchangeType = ExchangeType.Topic;
                exchange.IsDurable = true;
            });

        opts.ConfigureCatalogEventsPublishing();
    }

    private static void ConfigureCatalogEventsPublishing(this WolverineOptions opts)
    {
        opts.PublishMessagesToRabbitMqExchange<DishDeleted>(
            CatalogEventsRouting.Exchange,
            _ => CatalogEventsRouting.RoutingKeys.DishDeleted).UseDurableOutbox();
    }
}
