# Command handlers return response DTOs from Contracts

The owner requires command handlers to return ready response DTOs, avoiding another mapping step in Web.
Core may therefore reference its service's Contracts project as well as Domain.
This updates the Core dependency rule from [ADR-0013](0013-clean-architecture-service-projects.md); Contracts remains independent of Core, Domain, and Infrastructure.
