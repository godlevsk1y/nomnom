# CQRS with direct SQL read models

Backend features use CQRS through `Godleback.Shared.Core`, separating transactional commands from GET/read queries implemented with Dapper and explicit SQL.
Read queries map database results directly into response DTOs instead of loading domain entities, while commands retain domain rules and EF Core transactional persistence.
The owner chose this separation to establish a common feature implementation approach across the three backend services.
