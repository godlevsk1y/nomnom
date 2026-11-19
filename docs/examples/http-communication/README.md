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
The sample helper's backend-only dependency requires a client-neutral Shared boundary before Desktop can consume the same implementation.
