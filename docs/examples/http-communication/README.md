# HTTP communication references

The owner supplied these DirectoryService files as references for future Contracts/Communication implementations.
They are documentation samples, not compiled NomNom application code.
Only trailing whitespace and final newlines were normalized when copying them into the repository.

- [IDirectoryServiceCommunication.cs](IDirectoryServiceCommunication.cs): public communication interface and typed Result responses.
- [CommunicationErrors.cs](CommunicationErrors.cs): service-specific communication errors.
- [HttpCommunicationService.cs](HttpCommunicationService.cs): typed HttpClient adapter, Envelope unwrapping, logging, and cancellation handling.
- [DirectoryServiceOptions.cs](DirectoryServiceOptions.cs): base address and timeout configuration.
- [DirectoryServiceExtensions.cs](DirectoryServiceExtensions.cs): validated configuration and typed HttpClient registration.

Follow the [backend feature requirements](../../backend-development.md) when adapting these examples.
Replace DirectoryService names, routes, DTOs, and historical `Shared.*` namespaces with the target service's equivalents.
Preserve required HTTP status distinctions and invalid-response errors even where the original examples use a generic internal error.
Use Shared 1.1.0's `Error.ServiceUnavailable` classification for service-unavailability errors that must produce HTTP 503.
The Shared 1.1.0 helper still depends on ASP.NET Core and collapses invalid bodies and body transport failures into internal errors.
Resolve the [remaining client requirements](../../backend-development.md#remaining-client-compatibility-requirements) before Desktop consumes the same implementation.
