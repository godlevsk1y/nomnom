# Shared .NET implementation stack

NomNom uses C# and .NET 10, with WPF for the Windows desktop client and ASP.NET Core for Accounts, Catalog, and Photos.
Desktop runs exclusively on Windows using Microsoft's WPF runtime.
The owner chose one implementation language across the client and backend to simplify development while retaining independently running microservices.
This specifies the implementation stack for the [WPF and microservice architecture](0001-wpf-client-and-microservice-backend.md).
