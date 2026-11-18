FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY Directory.*.props global.json ./
COPY apps/CatalogService/src apps/CatalogService/src
RUN dotnet publish apps/CatalogService/src/CatalogService.Web -c Release -o /app
RUN dotnet tool install dotnet-ef --tool-path /tools --version 10.0.15
RUN Database__Host=localhost Database__Name=design Database__User=design Database__Password=design /tools/dotnet-ef migrations bundle --project apps/CatalogService/src/CatalogService.Infrastructure.Postgres --startup-project apps/CatalogService/src/CatalogService.Web --configuration Release --output /bundle/efbundle

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
USER root
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
USER app
ENTRYPOINT ["dotnet", "CatalogService.Web.dll"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS migration
WORKDIR /app
COPY --from=build /bundle/efbundle .
USER app
ENTRYPOINT ["./efbundle"]
