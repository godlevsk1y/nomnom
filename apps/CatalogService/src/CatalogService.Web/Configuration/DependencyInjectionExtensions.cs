using CatalogService.Core;
using CatalogService.Infrastructure.Postgres;
using CatalogService.Web.Logging;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Serilog;
using Serilog.Exceptions;

namespace CatalogService.Web.Configuration;

public static class DependencyInjectionExtensions
{
    public static IServiceCollection AddProgramDependencies(this IServiceCollection services, IConfiguration configuration) =>
        services
            .AddWebDependencies(configuration)
            .AddCore(configuration)
            .AddPostgresInfrastructure(configuration);

    private static IServiceCollection AddWebDependencies(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSerilogLogging(configuration);

        services.AddOpenApi();
        services.AddHealthCheckEndpoints(configuration);

        services.AddControllers();
        services.Configure<RouteOptions>(options =>
            options.LowercaseUrls = true
        );

        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.InvalidModelStateResponseFactory =
                context => new BadRequestObjectResult(
                    Envelope.Failure(
                        Error.BadRequest(
                            new ErrorMessage(
                                "invalid.model.state",
                                "The request is provided in the incorrect format."
                            )
                        )
                    )
                );
        });

        return services;
    }

    private static IServiceCollection AddSerilogLogging(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSerilog((sp, lc) => lc
            .ReadFrom.Configuration(configuration)
            .ReadFrom.Services(sp)
            .Enrich.FromLogContext()
            .Enrich.With<SourceNameEnricher>()
            .Enrich.WithExceptionDetails()
            .Enrich.WithProperty("ServiceName", "CatalogService"),
            preserveStaticLogger: true
        );

        return services;
    }

    private static IServiceCollection AddHealthCheckEndpoints(this IServiceCollection services,
        IConfiguration configuration)
    {
        var seqUrl = configuration["Seq:ServerUrl"] ??
                     throw new InvalidOperationException("Seq:ServerUrl is not configured.");

        services.AddHealthChecks()
            .AddCheck(
                name: "self",
                check: () => HealthCheckResult.Healthy(),
                tags: ["live"])
            .AddDbContextCheck<CatalogServiceDbContext>(
                name: "database",
                tags: ["ready"],
                customTestQuery: async (context, cancellationToken) =>
                    await context.Database.SqlQueryRaw<int>("SELECT 1 AS \"Value\"").SingleAsync(cancellationToken) == 1
            )
            .AddUrlGroup(
                uri: new Uri($"{seqUrl.TrimEnd('/')}/health"),
                name: "seq",
                tags: ["ready"],
                timeout: TimeSpan.FromSeconds(5)
            );

        return services;
    }
}
