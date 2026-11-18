using Npgsql;

namespace CatalogService.Web.Endpoints;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapCatalogHealth(this IEndpointRouteBuilder endpoints)
    {
        var health = endpoints.MapGroup("/health");
        health.MapGet("/live", () => Results.Text("Healthy"));
        health.MapGet("/ready", async (NpgsqlDataSource database, CancellationToken cancellationToken) =>
        {
            try
            {
                await using var connection = await database.OpenConnectionAsync(cancellationToken);
                await using var command = new NpgsqlCommand("SELECT 1", connection);
                await command.ExecuteScalarAsync(cancellationToken);
                return Results.Text("Healthy");
            }
            catch (Exception)
            {
                // Provider exception details can contain credentials. Do not log them.
                return Results.Text("Unhealthy", statusCode: StatusCodes.Status503ServiceUnavailable);
            }
        });
        return endpoints;
    }
}
