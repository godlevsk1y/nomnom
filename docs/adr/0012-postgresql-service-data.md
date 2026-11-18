# PostgreSQL for microservice data

Accounts, Catalog, and Photos use PostgreSQL 18 for their database data, consistent with the previously selected `ILIKE` operator for catalog name searches.
Each microservice retains ownership of its data under the [ownership decision](0007-initial-microservice-ownership.md).
Local development uses one PostgreSQL container with an isolated database per microservice and access controlled through roles or users.
Deployment topology remains undecided; this decision does not select storage for photo files.
