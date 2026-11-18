# Initial microservice ownership

The Accounts microservice owns Accounts, Profiles, credentials, assigned roles, and sessions.
Keeping these together supports atomic Profile and password changes, session revocation, and protection of the last active Administrator.

The Catalog microservice owns products, dishes, ingredient lists, recipes, Category and Base tags, and nutrition calculations and results.
Keeping recipes with dishes avoids cross-service coordination for recipe creation, dish deletion, and their conflicting requests.
Nutrition remains with its source data because it describes those products and dishes.
Catalog calculates nutrition when a dish is requested; see the [calculation-on-request decision](0009-nutrition-calculation-on-request.md).

The Photos microservice owns photo files and their technical metadata.
Catalog owns the association between a dish and its photo, including which photo to show and when to hide it.
This separates file management from catalog data while retaining the [coordinated deletion visibility requirement](0006-coordinated-catalog-deletion-visibility.md).
Permanent dish and photo cleanup can complete independently; see [the cleanup ordering decision](0008-independent-photo-cleanup.md).

Accounts confirms session validity and the current role; each microservice enforces permission rules for its own operations.
If current access cannot be checked, the [immediate access revocation decision](0004-immediate-access-revocation.md) requires temporary rejection.

The owner confirmed these boundaries in the [service responsibility discussion](https://github.com/godlevsk1y/nomnom/issues/14).
The [first-version requirements](../first-version.md#cross-service-interactions) define cross-service information, timing, and failure outcomes; implementation mechanisms remain undecided.
