# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src

RUN dotnet tool install dotnet-ef \
    --tool-path /tools \
    --version 10.0.11

COPY global.json Directory.Build.props Directory.Packages.props NuGet.Config ./

COPY apps/CatalogService/src/CatalogService.Web/CatalogService.Web.csproj \
     apps/CatalogService/src/CatalogService.Web/

COPY apps/CatalogService/src/CatalogService.Core/CatalogService.Core.csproj \
     apps/CatalogService/src/CatalogService.Core/

COPY apps/CatalogService/src/CatalogService.Domain/CatalogService.Domain.csproj \
     apps/CatalogService/src/CatalogService.Domain/

COPY apps/CatalogService/src/CatalogService.Contracts/CatalogService.Contracts.csproj \
     apps/CatalogService/src/CatalogService.Contracts/

COPY apps/CatalogService/src/CatalogService.Infrastructure.Postgres/CatalogService.Infrastructure.Postgres.csproj \
     apps/CatalogService/src/CatalogService.Infrastructure.Postgres/

RUN --mount=type=secret,id=github_nuget_credentials,env=NuGetPackageSourceCredentials_github,required=true \
    dotnet restore \
    apps/CatalogService/src/CatalogService.Web/CatalogService.Web.csproj \
    --configfile NuGet.Config

COPY apps/CatalogService/src/ apps/CatalogService/src/

RUN dotnet publish \
    apps/CatalogService/src/CatalogService.Web/CatalogService.Web.csproj \
    --configuration Release \
    --no-restore \
    --output /out/app \
    --disable-build-servers \
    -m:1 \
    /p:UseAppHost=false

FROM build AS bundle

RUN --mount=type=secret,id=github_nuget_credentials,env=NuGetPackageSourceCredentials_github,required=true \
    ASPNETCORE_ENVIRONMENT=Development \
    DOTNET_ENVIRONMENT=Development \
    Seq__ServerUrl=http://seq \
    ConnectionStrings__CatalogServiceDbContext="Host=localhost;Port=5432;Database=design_time;Username=design_time;Password=unused" \
    /tools/dotnet-ef migrations bundle \
    --project apps/CatalogService/src/CatalogService.Infrastructure.Postgres \
    --startup-project apps/CatalogService/src/CatalogService.Web \
    --context CatalogServiceDbContext \
    --configuration Release \
    --no-build \
    --output /out/efbundle \
    --verbose

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime-base

WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_ENVIRONMENT=Development \
    DOTNET_ENVIRONMENT=Development \
    DOTNET_BUNDLE_EXTRACT_BASE_DIR=/tmp/dotnet-bundle

USER $APP_UID

FROM runtime-base AS migrator

COPY --from=bundle --chmod=755 /out/efbundle ./efbundle
COPY --from=build /out/app/appsettings.json ./appsettings.json

ENTRYPOINT ["./efbundle"]

FROM runtime-base AS final

USER root

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

USER $APP_UID

COPY --from=build /out/app ./

EXPOSE 8080

ENTRYPOINT ["dotnet", "CatalogService.Web.dll"]
