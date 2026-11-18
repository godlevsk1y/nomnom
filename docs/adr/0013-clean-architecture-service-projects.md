# Five-project Clean Architecture per microservice

Each backend microservice uses its own solution with Domain, Core, Infrastructure.Postgres, Web, and Contracts projects under its application-name prefix.
The owner chose explicit project separation over the proposed single-project scaffold, accepting additional structure before implementing product functionality.
Contracts contains DTOs and will later contain typed HTTP clients for synchronous microservice communication.

Domain has no project references, while Core references Domain.
Infrastructure.Postgres references Core and Domain; Web references Core, Infrastructure.Postgres, and Contracts.
Contracts has no references to other projects in its microservice, keeping transport contracts separate from the domain model and business logic.
