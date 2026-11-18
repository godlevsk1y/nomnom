using CatalogService.Infrastructure.Postgres;
using CatalogService.Web.Endpoints;

var builder = WebApplication.CreateBuilder(args);
try
{
    builder.Services.AddCatalogDatabase(builder.Configuration);
}
catch (InvalidOperationException error) when (error.Message.StartsWith("Required setting Database:"))
{
    Console.Error.WriteLine(error.Message);
    Environment.ExitCode = 1;
    return;
}
var app = builder.Build();
app.MapCatalogHealth();
app.Run();
