# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props NuGet.Config ./
COPY apps/CatalogService/ apps/CatalogService/
RUN --mount=type=secret,id=nuget_credentials,required=true \
    NuGetPackageSourceCredentials_github="$(cat /run/secrets/nuget_credentials)" \
    dotnet restore apps/CatalogService/CatalogService.slnx

FROM build AS publish
RUN dotnet publish apps/CatalogService/src/CatalogService.Web \
    --configuration Release --no-restore --output /out/web /p:UseAppHost=false

FROM build AS bundle
ARG TARGETARCH
RUN dotnet tool install dotnet-ef --version 10.0.0 --tool-path /tools --source https://api.nuget.org/v3/index.json
RUN --mount=type=secret,id=nuget_credentials,required=true \
    case "$TARGETARCH" in amd64) bundle_arch=x64 ;; *) bundle_arch="$TARGETARCH" ;; esac && \
    NuGetPackageSourceCredentials_github="$(cat /run/secrets/nuget_credentials)" \
    /tools/dotnet-ef migrations bundle \
    --project apps/CatalogService/src/CatalogService.Infrastructure.Postgres \
    --startup-project apps/CatalogService/src/CatalogService.Web \
    --configuration Release --self-contained --target-runtime linux-${bundle_arch} \
    --output /out/efbundle \
    -- --ConnectionStrings:CatalogServiceDbContext="Host=localhost" --Seq:ServerUrl=http://localhost:5341

FROM mcr.microsoft.com/dotnet/runtime-deps:10.0 AS migrations
RUN apt-get update && apt-get install -y --no-install-recommends libgssapi-krb5-2 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=bundle /out/efbundle ./efbundle
COPY apps/CatalogService/src/CatalogService.Web/appsettings.json ./appsettings.json
USER $APP_UID
ENTRYPOINT ["./efbundle"]

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS app
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=publish /out/web ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "CatalogService.Web.dll"]
