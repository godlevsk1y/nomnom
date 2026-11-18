# Shared .NET implementation stack

NomNom uses C# and .NET 10, with WPF for the desktop client and ASP.NET Core for Accounts, Catalog, and Photos.
The owner chose one implementation language across the client and backend to simplify development while retaining independently running microservices.
This specifies the implementation stack for the [WPF and microservice architecture](0001-wpf-client-and-microservice-backend.md).
Desktop uses [LibreWPF for macOS execution](0015-librewpf-desktop-on-macos.md) while preserving WPF and .NET 10.
