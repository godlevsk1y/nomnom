# Photo removal notifications

After a successful photo replacement or explicit removal, Catalog notifies Photos through a message broker.
The former file remains accessible through its saved link until Photos processes the notification and soft-deletes the file.
Photos then rejects new reads and permanently removes the file after a minimum of 336 hours from file soft deletion.

The owner chose delayed link revocation for these operations to simplify implementation instead of immediately hiding every detached file.
Repeated processing preserves the original retention time, and cleanup must not remove a file currently referenced by a successfully saved dish.
Dish deletion still [immediately hides its current photo](0006-coordinated-catalog-deletion-visibility.md), independently of notification delivery.

The owner confirmed these rules during the [model-readiness discussion](https://github.com/godlevsk1y/nomnom/issues/16).
