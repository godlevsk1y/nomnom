# Applications

Applications live here as siblings: `AuthService`, `CatalogService`, `FileService`, and `Desktop`.
Each application has its own PascalCase `.slnx` solution beside `src/` and `tests/` directories.
Production projects belong in `src/`; application test projects belong in `tests/`.

Follow the [foundation conventions](../docs/development-foundation.md) for project names, references, service ownership, and Desktop settings.
The [CatalogService scaffold](CatalogService/README.md) establishes the backend pattern.
The [AuthService scaffold](AuthService/README.md) follows that pattern with its own database and migration bundle.
The [FileService foundation](FileService/README.md) follows that pattern for Photos.
The [Desktop scaffold](Desktop/README.md) opens an empty WPF window independently of Compose.
