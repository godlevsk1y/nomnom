using Wolverine;
using Wolverine.RabbitMQ;

namespace CatalogService.Core.Messaging;

public static class RabbitMqConfiguration
{
    private const string CatalogEventsExchange = "catalog.events";
    
    public static void ConfigureRabbitMq(this WolverineOptions opts, string connectionString)
    {
        opts.UseRabbitMq(new Uri(connectionString))
            .AutoProvision()
            .EnableWolverineControlQueues()
            .UseQuorumQueues()
            .DeclareExchange(CatalogEventsExchange, exchange =>
            {
                exchange.ExchangeType = ExchangeType.Topic;
                exchange.IsDurable = true;
            });
    }

    private static void ConfigureCatalogEventsPublishing(this WolverineOptions opts)
    {
        
    }
}