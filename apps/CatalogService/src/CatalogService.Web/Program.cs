using CatalogService.Infrastructure.Postgres;
using CatalogService.Web;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddCatalogDatabase(builder.Configuration);
var app = builder.Build();
app.MapCatalogHealth();
app.Run();
