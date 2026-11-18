# Separate EF Core migration containers

Each backend microservice applies EF Core migrations through a migration bundle in a dedicated container built from its Dockerfile.
Its application starts only after its migration container completes successfully, separating schema changes from application startup and preventing startup after migration failure.
PostgreSQL infrastructure scripts create databases and roles; Infrastructure.Postgres owns its DbContext, entity configurations, and schema migrations.

The owner chose one PostgreSQL login role per microservice, shared by its application and migration containers.
This gives the running application schema-change permissions within its own database; other microservices' databases remain isolated.
