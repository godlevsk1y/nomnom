# Coordinated catalog deletion visibility

Dish deletion hides the dish, ingredient list, recipes, and current photo as one set, including when a participating service fails.
The owner chose consistent visibility over allowing each service to expose its own stage of deletion.
If a service cannot check the current deletion state, it returns a temporary error instead of relying on stale state.
This guarantee requires coordination across services; the [ownership decision](0007-initial-microservice-ownership.md) defines service boundaries, while coordination mechanisms remain undecided.
It does not wait for photo notification delivery; previously replaced or explicitly removed files follow the [photo notification lifecycle](0010-photo-removal-notifications.md).
