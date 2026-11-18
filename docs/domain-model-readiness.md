# Domain model readiness

This assessment covers the [model-readiness discussion](https://github.com/godlevsk1y/nomnom/issues/16).
It checks the documented model before physical data, API, and service-interaction design; there is no application implementation to verify.

## Confirmed assessment

The core domain model is sufficient to start physical design with the explicit limitations below.
The owner confirmed this assessment during the model-readiness discussion.
The assessment does not declare every first-version interface behavior resolved.
The review found no additional blocking domain decision after the owner resolved nutrition calculation and the photo lifecycle.

## Decisions from the review

- Catalog calculates nutrition when a dish is requested, using inputs that existed together in one consistent catalog state.
  This replaces delayed recalculation and its 60-second deadline; see [ADR 0009](adr/0009-nutrition-calculation-on-request.md).
- Each dish has its own optional photo; different dishes cannot share a photo file.
- Catalog notifies Photos through a message broker after photo replacement or explicit removal.
  The former link works until Photos processes the notification and soft-deletes the file.
  Photos then rejects new reads and permanently removes the file after at least 336 hours; see [ADR 0010](adr/0010-photo-removal-notifications.md).
- Dish deletion immediately hides the current photo, independently of notification delivery, as required by [ADR 0006](adr/0006-coordinated-catalog-deletion-visibility.md).
  Previously replaced or explicitly removed files follow their own deletion lifecycle.
- The owner declined a separate follow-up issue for unresolved catalog interface behavior.
- Coordination between initial Administrator provisioning and ordinary registration remains an implementation-design question.
  This review adds no registration restriction.

## Explicit limitations

The [open first-version decisions](first-version.md#open-decisions) remain visible, including search patterns, recipe navigation, list refresh, confirmations, and partially loaded forms.
Their existence prevents treating this assessment as a complete interface specification.
The broker technology, reliable delivery, retry mechanisms, concurrent-operation coordination, numeric storage, and physical schemas remain design work.
The photo lifecycle requires cleanup to preserve currently referenced files, including during concurrent dish saves.

## Verification

The review checked the customer requirements, first-version requirements, glossary, architecture decisions, and the parent decision map.
All eleven predecessor issues were closed; their status alone was not treated as proof that every documented open question was resolved.
The review checked the local document diff for consistency and whitespace errors.
These document checks do not verify application behavior, CI, or deployment.
