using CatalogService.Infrastructure.Postgres;
using CatalogService.Web.Endpoints;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCatalogDatabase(builder.Configuration);
var app = builder.Build();
app.MapCatalogHealth();
app.Run();
