# NomNom

NomNom is a culinary catalog of dishes, ingredients, photos, and recipes.

The repository provides shared .NET 10 settings, isolated PostgreSQL databases, and AuthService, CatalogService, and FileService foundations.
All three services include health checks and shared logging; product operations are not implemented yet.

- [Local setup and acceptance checks](docs/local-development.md)
- [Linux CI and package access prerequisites](docs/local-development.md#continuous-integration)
- [AuthService startup](apps/AuthService/README.md)
- [CatalogService startup](apps/CatalogService/README.md)
- [FileService startup](apps/FileService/README.md)
- [Standalone Desktop startup](apps/Desktop/README.md)
- [Application layout and architecture conventions](docs/development-foundation.md)
- [Backend feature requirements](docs/backend-development.md)
- [Customer requirements](requirements.md)
- [First-version requirements](docs/first-version.md)
- [Domain vocabulary](GLOSSARY.md)
