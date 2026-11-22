# First version

This document records the first-version requirements confirmed by the owner.
It refines the [initial customer requirements](../requirements.md).
The remaining decisions are listed at the end.

## Purpose and application

NomNom provides one shared catalog with a user account system.
The client is a WPF application that runs only on Windows.
Multiple WPF clients can work with the shared catalog concurrently.
The backend uses microservices to practise production development of a working distributed system.
Each microservice owns its data; see [the architecture decision](adr/0001-wpf-client-and-microservice-backend.md).

## Confirmed microservice responsibilities

The backend has three microservices: Accounts, Catalog, and Photos.

| Microservice | Owned data and responsibilities |
| --- | --- |
| Accounts | Accounts, Profiles, credentials, assigned roles, and sessions. |
| Catalog | Products, dishes, ingredient lists, recipes, Category and Base tags, nutrition calculations and results, and dish-photo associations. |
| Photos | Photo files and their technical metadata, including file storage, serving, and permanent removal. |

Accounts confirms session validity and the current role.
Each microservice enforces permission rules for its own operations.
If current access cannot be checked, the server temporarily rejects the request under the existing session requirements.
Catalog derives the author and last editor from the Account confirmed by access validation, rather than trusting form fields.
Catalog references Accounts by their stable identity, independently of reusable logins.
Catalog determines which photo belongs to a dish, which photo to show, and when to hide it.
When Account deletion removes an author's association with a catalog record, Catalog preserves the record without assigning another author.
Catalog owns clearing that association; Accounts owns the Account deletion state.
See the [initial ownership decision](adr/0007-initial-microservice-ownership.md) and the [service responsibility discussion](https://github.com/godlevsk1y/nomnom/issues/14).

## Cross-service interactions

Each owning microservice is the source of truth for its data and rules.
The following table defines required information and outcomes without selecting APIs or message formats.
Photo replacement and removal notifications use a message broker; the broker technology remains undecided.

| Interaction | Required information and source | Timing and failure outcome |
| --- | --- | --- |
| Check access to an operation | Accounts confirms the Account identity, session validity, and current role; the executing microservice applies its permission rules. | Required before authorization. If current access cannot be checked, reject temporarily without ending the session. |
| Display an author or last editor | Accounts supplies the referenced Account's current name or deleted state. Catalog owns the reference. | If access succeeds but author details are unavailable, show the available record with an explanation. A loading failure does not establish deletion. |
| Store a new photo | Photos confirms storage and identifies the stored file. Catalog owns the association saved with the dish. | Attempt before saving the new association. Upload failure allows dish saving without the new photo; failed replacement preserves the previous photo. |
| Clean up a replaced or explicitly removed photo | Catalog sends a notification through a message broker. Photos owns the file's deletion state and removal. | On notification processing, Photos soft-deletes the file and stops serving it, including through saved links. Permanent removal follows after at least 336 hours from file soft deletion. |
| Serve a dish photo | Catalog determines the dish's current photo and its deletion visibility. Photos supplies the file's deletion state. Accounts confirms current access. | A former file remains accessible after replacement or explicit removal until Photos soft-deletes it. Dish deletion immediately hides the current photo. If required access or deletion state cannot be checked, return a temporary error. |
| Clear deleted Account references | Accounts supplies the stable identity of the permanently deleted Account. Catalog clears matching author and last-editor references. | Asynchronous. Delayed processing never permits displaying the deleted user's name or transferring authorship. |
| Permanently remove a deleted dish's photo | Catalog preserves the file identity and original dish soft-deletion time independently of the dish record. Photos performs file removal. | Asynchronous, after the minimum 336-hour retention period. Retry after recovery without resetting the original retention period. |
| Clean up an unassociated upload | Catalog confirms the association state; Photos owns file cleanup. | Deferred. Postpone if Catalog is unavailable; coordinate with dish saving to avoid removing a referenced file. |

Nutrition calculation remains internal to Catalog, which owns its inputs and calculates results when a dish is requested.
The calculation requirements govern precision, display, and calculation failures.
Access checks and current dish-photo visibility cannot depend solely on delayed notifications.

### Required scenario checks

| Scenario | Responsible owner and required outcome |
| --- | --- |
| Session revocation or role change | Accounts supplies current access state; Catalog and Photos enforce it for new requests. Previously authorized operations may complete. |
| Conflicting catalog changes | Catalog enforces the existing sequential processing outcomes, relationship rules, product-name uniqueness, and atomic dish saving. |
| Product changes and nutrition calculation | Catalog calculates nutrition when a dish is requested, using saved product values, the dish's ingredient list, and yield. |
| Dish deletion while Photos is unavailable | Catalog hides the dish, ingredient list, recipes, and photo together. Permanent dish cleanup can finish before photo cleanup; the durable instruction survives independently. |

Apart from the selected broker for photo notifications, coordination, durable delivery, retry mechanisms, and physical storage remain implementation decisions.

## Catalog operations

Products, dishes, and recipes each support adding, editing, soft deletion, and viewing.

## Catalog identity and authorship

Renaming or editing a product, dish, or recipe preserves its identity and existing references.
Changing a product's nutrient values changes the same product referenced by existing ingredient lists.
Matching names or content do not make separate records the same record.

Product names must be unique among products that are not soft-deleted.
Separate dishes may have identical names and content, including their ingredient lists, yields, and tags.
Separate recipes may have identical names and preparation text, including recipes belonging to the same dish.
The system neither merges nor rejects dishes or recipes because their names or content match.
The interface does not use record numbers to distinguish dishes or recipes with identical names.

Each product, dish, and recipe has exactly one original author: the user who created it.
Editing a record does not change its author.
Authorship does not change role permissions.
Permanent Account deletion may clear the author association without assigning another author.

Each product, dish, and recipe records its last editor and last modification time.
On creation, the last editor is the author.
Each saved user edit updates the last editor and last modification time.
The first version does not retain a history of all edits.

## Fields

A product requires a name and protein, fat, and carbohydrate values per 100 g of product.
Each product describes food in a specific state.
The product name distinguishes states of the same food, such as dry rice and cooked rice.
A dish has a name, category, base, yield, photo, and ingredient list.
The dish catalog includes drinks, sauces, desserts, and preparations such as dough.
A dish photo is optional.
Each dish has its own photo; different dishes cannot share a photo file.
Category and Base are distinct kinds of tag in the dish tag catalog.
A dish has separate references to exactly one Category and exactly one Base.
Category describes the kind of dish, such as soup.
Meal timing and dietary properties do not define its category.
Base describes the component that gives a dish its culinary identity, such as meat.
The base need not be the ingredient with the greatest weight; water does not become the base of chicken soup by weight.
If no listed base fits or no single base characterizes a dish, users select «Другое».
The first version provides predefined tags; users cannot add, edit, or delete them.
Users select both tags when adding or editing a dish; the system displays explanations and requires both values.
The system does not classify dishes automatically from their ingredients.
The [dish tag catalog](dish-tags.md) defines category and base values, explanations, selection examples, and fallback rules.
Yield is the mass of the finished dish in grams.
A recipe has a name, preparation text, and a link to its dish.

## Saving dish photos

When a user selects a new photo, the client attempts to store the file before saving the dish with its photo association.
Catalog accepts a new photo association only after file storage has been confirmed.
If photo upload fails, the client still attempts to save the valid dish without the new photo.
After confirmed dish creation without its selected photo, the client displays “Блюдо сохранено без фотографии” and explains the upload failure.
Users can add the photo later by editing the dish.
The client reports dish saving failures or unconfirmed outcomes under the existing save and session requirements.
If a replacement photo upload fails, the client saves other valid dish changes while preserving the previous photo.
After confirmed saving, the client displays “Блюдо сохранено, фотография не заменена” and explains the upload failure.
Explicit photo removal is a separate user action.
After a successful photo replacement, the dish references the new file.
Changing or explicitly removing the association alone does not immediately revoke access to the former file through its saved link.
These reads still require a valid session and current access permissions.
Catalog notifies Photos through a message broker after a photo is successfully replaced or explicitly removed.
Photos soft-deletes the former file when it processes the notification and permanently removes it after 14 days (336 hours).
The retention period starts when Photos soft-deletes the file.
After file soft deletion, Photos rejects new reads, including reads through saved links.
Repeated notification processing preserves the original soft-deletion time and does not restart retention.
Cleanup must coordinate with concurrent dish saving so it never removes a file currently referenced by a successfully saved dish.
The owner chose delayed link revocation after replacement or explicit removal to simplify implementation.
Dish deletion still hides its current photo immediately, independently of notification delivery, under the existing coordinated-visibility rule.
Previously replaced or explicitly removed files follow their own notification and retention lifecycle.
See the [photo notification decision](adr/0010-photo-removal-notifications.md).

Photos owns cleanup of uploaded files that never receive a dish association, including files abandoned after form closure or rejected dish saving.
Catalog confirms whether a file has a dish association; if Catalog is unavailable, Photos postpones cleanup.
Cleanup must coordinate with concurrent dish saving so a successfully saved dish never references a file removed by this cleanup.
The cleanup delay and coordination mechanisms remain implementation decisions.

## Names and preparation text

Product, dish, and recipe names are required and contain between 1 and 200 characters after trimming leading and trailing whitespace.
Names occupy one line and may contain letters from any language, digits, and punctuation.
Recipe preparation text is required and contains between 1 and 20,000 characters after trimming leading and trailing whitespace.
Preparation instructions use plain text with line breaks and do not support text formatting.
The system rejects names or preparation text containing only whitespace.

Product names are compared without regard to case, leading or trailing whitespace, or repeated spaces.
Before saving a product name, the system trims leading and trailing whitespace and replaces repeated spaces with one space.
The system preserves the entered letter case.
The letters `е` and `ё`, different punctuation marks, and Latin and Cyrillic letters remain distinct when comparing product names.
The uniqueness check applies when creating or renaming a product.
Users may reuse a soft-deleted product's name; existing ingredient lists continue to reference the original product.

## Search, filters, and list order

Dish, product, and recipe lists support search by the record's name.
Dish search applies as users type, together with the category filter.
A dish must match the search text and belong to any selected category.
Selecting no categories includes all categories.
The first version provides no Base filter.
The owner selected the database `ILIKE` operator for name matching.
Search patterns, wildcard handling, whitespace handling, and linguistic normalization remain undecided.
Live search for products and recipes also remains undecided.
The [catalog behavior discussion](https://github.com/godlevsk1y/nomnom/issues/15) tracks these remaining decisions.

Dish, product, and recipe lists sort by name without regard to case.
Records with the same name retain creation order, with earlier records first.
Editing a record does not change its creation order.

## Empty results and unavailable data

The interface distinguishes an empty catalog, no matching search results, and a loading failure.
When no records match, the client preserves the search text and selected filters.
After a loading failure, the client explains the error and offers a retry.
If related data is unavailable, the client displays the available part of the record and explains what is unavailable.
Unavailable nutritional values do not appear as zeroes; the nutrition calculation rules below still apply.
If access validation succeeds but author details cannot be loaded, the client displays “Сведения об авторе недоступны” with the available record data.
The client displays “Удалённый пользователь” only for confirmed Account deletion or an author association already cleared after deletion.

## Selecting dishes and recipes

When selecting a dish, users see its name, category, base, yield, and author.
When selecting a recipe, users see its name, linked dish, and author.
Users can inspect a dish's ingredient list or a recipe's preparation text before selecting it.
If all displayed information matches, separate records may look identical but remain independent.

## Recipe browsing

Users open a recipe from a list and return to that list with Back.
Whether the list contains all recipes or only those of a selected dish remains undecided.

The initial requirements specify previous/next navigation and opening the next recipe after deletion, or the first after deleting the last.
Whether list browsing replaces those original rules remains undecided.
Returning to the list after deletion has not been confirmed.

## Numeric input

Ingredient weights and dish yields use grams, allow at most two decimal places, and must be greater than zero.
The first version sets no domain upper limit on ingredient weights or dish yields.
Product protein, fat, and carbohydrate values use grams per 100 g and allow at most two decimal places.
Each nutrient value must be between 0 and 100, inclusive.
The sum of protein, fat, and carbohydrate values must not exceed 100 g per 100 g of product.

## Nutrition calculations

The system calculates the total protein, fat, and carbohydrate content of a dish from its ingredients.
The system also calculates calorie content from protein, fat, and carbohydrate values.
Calorie content in kilocalories equals four times protein grams, plus nine times fat grams, plus four times carbohydrate grams.
The first version assumes that preparation may change dish weight but preserves the total protein, fat, and carbohydrate content of its ingredients.
The calculation does not model nutrient losses or separate energy contributions from alcohol, fibre, or other components outside these three nutrient fields.

For each nutrient, an ingredient contributes its product's value per 100 g multiplied by the ingredient weight and divided by 100.
The dish total is the sum of its ingredient contributions.
The value per 100 g of finished dish is the dish total multiplied by 100 and divided by the dish yield.
The same conversion applies to calorie content.
Calculated nutrients may exceed 100 g per 100 g of finished dish; the system accepts these results without capping them.

### Precision and display

The system preserves intermediate calculation precision and rounds only final values for display.
Calorie content and values per 100 g use unrounded nutrient values.
The system displays protein, fat, carbohydrates, and calorie content for both the whole dish and 100 g of finished dish.
Nutrients use grams; calorie content uses kilocalories.
All four displayed values use exactly two decimal places, including trailing zeroes.
The system rounds to the nearest hundredth; exact halfway values round upward, so 1.234 becomes 1.23 and 1.235 becomes 1.24.

### Calculation examples

Product nutrient values are grams per 100 g; ingredient weights and yields are grams.
All products in these examples have zero fat and carbohydrates.
The two products in the second example are distinct catalog entries.
Displayed zeroes do not replace positive values in subsequent calculations.

| Product protein | Ingredient weight | Yield | Whole-dish protein, g | Whole-dish calories, kcal | Protein per 100 g, g | Calories per 100 g, kcal |
| --- | --- | --- | --- | --- | --- | --- |
| 49.00 | 0.01 | 3.00 | 0.00 | 0.02 | 0.16 | 0.65 |
| 49.00 for each of two products | 0.01 each | 1.00 | 0.01 | 0.04 | 0.98 | 3.92 |
| 1.25 | 0.10 | 1.00 | 0.00 | 0.01 | 0.13 | 0.50 |
| 0.01 | 0.01 | 0.01 | 0.00 | 0.00 | 0.01 | 0.04 |
| 100.00 | 100.00 | 50.00 | 100.00 | 400.00 | 200.00 | 800.00 |

### Calculation errors

Saving valid dish data does not depend on calculating its nutritional value.
Dish details and the entire ingredient list remain subject to the all-or-nothing saving rule.
If calculation fails during a read, the system returns the available dish data and an explanation.
The client displays "Nutritional value unavailable" instead of numeric nutritional values.
Numeric representation and storage limits remain implementation decisions; they do not establish a domain maximum for ingredient weights or dish yields.

### Product changes

Changes to a product's nutrient values affect the calculated nutrient and calorie values of existing dishes that use that product.
Catalog calculates these values when a dish is requested, using saved product values, the dish's ingredient list, and yield.

### Calculation on request

The backend calculates a dish's nutritional value while processing a request for that dish.
Catalog reads the ingredient weights, dish yield, and product nutrient values from its database.
The application calculates the nutritional value from those inputs.
Catalog stores protein, fat, and carbohydrate values only for products.
Catalog stores neither calorie content nor calculated dish nutrition.
Each response uses product values, ingredient weights, and yield that existed together in one consistent catalog state.
Concurrent changes cannot make one response combine inputs that never existed together.
The same rule applies after dish creation and changes to product values, ingredient lists, or yield.
The first version does not require background recalculation or a waiting period for updated results.
If calculation fails, the response follows the calculation-error rules instead of returning an earlier result as current.
An already open WPF screen may retain previously loaded values until its next request; automatic refresh remains undecided.
This replaces the earlier delayed-recalculation requirement and its 60-second deadline.
See the [calculation-on-request decision](adr/0009-nutrition-calculation-on-request.md).

## Relationships

A dish has an ingredient list.
Each ingredient identifies a product and its weight in that dish.
A dish can have no recipes, one recipe, or several recipes.
Users can add a recipe to a dish that already has recipes.
Each recipe belongs to one dish.
An existing recipe cannot be moved to another dish.
All recipes of a dish share its ingredient list and yield.
Variants with different products or ingredient weights are separate dishes; recipes describe alternative preparation instructions for the same composition.
Editing an existing dish's ingredient list preserves the dish and its linked recipes; recipe texts remain unchanged.

## Ingredient list rules

A dish must have at least one ingredient when added or edited.
Each product can appear at most once in a dish's ingredient list.
Ingredient order does not change the dish's composition.
The system saves dish details and the entire ingredient list together when adding or editing a dish.
If saving fails, the system applies none of those changes.

## Catalog deletion

### Visibility and failures

Soft deletion retains a record but hides it from ordinary lists and search.
Soft-deleted products and recipes also become unavailable to new direct-access requests, including requests through saved links.
Soft deletion hides a dish and its ingredient list together.
The system rejects product deletion while any dish's ingredient list references the product, including soft-deleted dishes.
Soft deletion of a dish also soft-deletes its recipes.
After the server confirms successful dish deletion, new requests cannot retrieve the dish, its ingredient list, or any of its recipes.
This guarantee applies to lists, search, and direct access through saved links.
A dish's photo also becomes unavailable to new requests, including requests through saved photo links, after successful dish deletion.
Previously loaded screens may retain their displayed data until their next server request.
This allowance includes a previously loaded photo.
Failures during dish deletion must not expose a partially deleted set of the dish, its ingredient list, recipes, and photo.
The system either preserves their prior availability or hides the entire set.
If a service cannot check the current deletion state, it returns a temporary error instead of data based on stale state.
If the deletion outcome is unknown, the client reports "Deletion could not be confirmed" rather than success or confirmed failure.
Repeated internal processing of soft deletion safely skips records already deleted and preserves their original deletion times.
It still completes unfinished deletion work for related records.
A separate repeated user deletion request still returns "Record not found", as specified under concurrent changes.
See the [coordinated deletion visibility decision](adr/0006-coordinated-catalog-deletion-visibility.md) for this consistency trade-off.
The first version does not support restoring soft-deleted catalog records.

### Retention

The retention period for each soft-deleted catalog record is 14 days, starting at its soft deletion.
This period is a minimum of 336 hours from successful soft deletion.
A background process deletes soft-deleted records permanently after the retention period; the first version sets no maximum cleanup delay.
Deleting a dish preserves the original deletion time and retention period of any recipe already soft-deleted.
Such a recipe may be permanently deleted before its dish once the recipe's own retention period ends.
A deleted dish's photo has the same minimum 336-hour retention period, starting from the dish's successful soft deletion.

### Permanent cleanup

After its 336-hour retention period, a dish's ingredient list may be permanently deleted even if recipe or photo cleanup is delayed.
Once that ingredient list is removed, its references no longer block product deletion; references from other ingredient lists still block it.
After a partial failure, background cleanup automatically retries the remaining work when the affected service becomes available.
Repeated cleanup treats already removed data as successfully cleaned up, preserves original retention periods, and never restores deleted data.
The dish record is permanently deleted only after its ingredient list and all its recipes have been permanently removed.
Permanent dish deletion does not wait for permanent photo deletion.
If Photos is unavailable, the photo file may remain after the dish record has been permanently deleted.
Photo cleanup must resume after recovery even when the dish record no longer exists.
Catalog preserves the photo cleanup instruction independently of the dish record, including across restarts and Photos outages.
Photos removes the file after recovery, subject to the original retention period.
The photo remains unavailable to new requests throughout this delay.
See the [independent photo cleanup decision](adr/0008-independent-photo-cleanup.md) for this change in cleanup ordering.

The [catalog deletion discussion](https://github.com/godlevsk1y/nomnom/issues/13) is the work item for these requirements.

## Forms and unsaved changes

Closing a form discards its unsaved changes without confirmation, including when the user signs out voluntarily.
Voluntary sign-out requires no additional confirmation.
The existing confirmations for dish, product, and recipe deletion and recipe editing remain required.
The first version adds no confirmations for creating records or saving other catalog edits.

## Initial Administrator appointment

During initial deployment, the system automatically creates the first Administrator when the database contains no Accounts.
Ordinary registration accepts Chef or Manager, with Chef as the default.
Registration through the API cannot assign Administrator.
The operator supplies the first Administrator's first name, last name, login, and password through deployment settings.
The system applies registration validation rules to those names, login, and password.
Deployment against a nonempty Account store does not create another Administrator or reset existing credentials.
Concurrent initial deployments must create exactly one initial Administrator.
Handling missing or invalid provisioning data is deferred to later implementation design.
The [Account administration decision](adr/0019-administrator-account-management.md) replaces the earlier catalog-only permission boundary.

## User permissions

Users must register and sign in before accessing the shared dish catalog.
All signed-in users can view the shared dish catalog.
The system has exactly three roles: Administrator, Manager, and Chef.
New accounts receive the Chef role by default; registration may explicitly select Manager.
The [customer role permissions](../requirements.md#role-permissions) govern access to catalog operations.
Only Administrators can create, list, view, edit, and delete Accounts through the administrative API, including Accounts of other Administrators.
Administrative editing includes Profile data, login, and role.
Administrators manage active Accounts through the Users tab in WPF.
The tab shows a paginated list and the selected Account's editable details. The Account ID is read-only.
Administrators can create an Account of any role, replace an Account's password in a separate dialog, and delete an Account after confirmation.
Ordinary registration remains separate from administrative Account creation and cannot assign Administrator.
Administrative creation requires first name, last name, login, and password; it defaults to Chef and accepts any of the three roles.
Administrative creation and editing preserve the existing name, login, and password validation rules.
Administrators can set a new Account password without knowing the current password.
Administrative responses never return passwords or password hashes.
Administrative lists are paginated and search first name or last name, without searching login.
Deleted Accounts are unavailable through administrative lists, direct reads, and edits; this work adds no deleted-Account filter.
The [Account administration specification](https://github.com/godlevsk1y/nomnom/issues/68) defines the API contract, implementation details, and planned verification.
Administrators and Managers can view, add, edit, and delete products and dishes, regardless of authorship.
Chefs can view dishes and their ingredient lists. The Products tab and standalone Product API are restricted to Administrators and Managers.
All three roles can view recipes. Administrators can also add, edit, and delete recipes, regardless of authorship.
The WPF work for product and dish management leaves the Recipes tab visible and empty for every role. Recipe browsing and management are deferred.
Users of every role can edit their own Profile and change their own password under the same rules.

## Sessions and access

Successful sign-in creates a separate session for the Account.
An Account may have multiple concurrent sessions, including sessions on different devices.
A new sign-in does not end existing sessions.

A session expires 30 days (720 hours) after sign-in.
Activity and restarting WPF do not extend this period; there is no separate inactivity timeout.
WPF preserves the sign-in across application restarts and checks the session with the server before opening the catalog.
After expiration, the user must sign in again with their login and password.

Ordinary sign-out ends only the current session.
The first version provides no device or session list and no separate action to end all sessions.
Successful password change through the Profile preserves the current session and ends all other sessions of that Account.
Changing a password does not extend the current session's original expiration time.
Deleting an Account ends all its sessions.

After the server confirms session revocation, it rejects every new protected request using that session.
A role change preserves the Account's sessions.
After the server confirms a role change, it checks new requests against the new permissions.
The server may complete an operation authorized before session revocation or a role change.
These rules apply across all backend services, regardless of permissions still displayed by a WPF client.
See the [immediate access revocation decision](adr/0004-immediate-access-revocation.md) for the availability trade-off.

The client discovers access changes through server requests; the first version does not poll for them in the background.
An open screen may display previously loaded data until the next server request.
When the server reports that a session has ended, the client closes the catalog and displays the sign-in screen with an explanation.
It closes open forms and clears loaded data and unsaved input.
Signing in again does not restore those forms or their data.
If a session remains valid but the current role forbids an operation, the client explains the denial and updates the available actions.
Permission denial alone does not sign the user out.
If the role no longer permits saving an open form, the client disables saving and preserves its input for copying until closure.

A network failure alone does not end a session or require another sign-in.
The application displays the connection error and allows the user to retry the request.
It preserves entered data in open forms during the network failure.
If the server cannot check current access, it temporarily rejects the request without ending the session.
The client reports a temporary error; the server does not authorize the operation using previous permissions.

If the server is unreachable during sign-out, the client allows local sign-out and reports that server-side termination was not confirmed.
Local sign-out clears saved sign-in data and closes the catalog.
Without confirmed revocation, the server-side session may remain valid until expiration or another revocation event.

If the response to a write request is lost, the client reports that saving could not be confirmed.
It does not automatically repeat the write, because the server may already have saved the data.

The client ignores responses from a previous session after sign-out or a change of Account.
Those responses cannot open screens, change the current Account's displayed data, or show a successful-save message.

The [authentication design](authentication.md) records confirmed session mechanisms and proposed implementation details.
The [session design discussion](https://github.com/godlevsk1y/nomnom/issues/6) is the work item for these requirements.

## Concurrent changes

The first version does not reject a change merely because another client changed the record after the form opened.
Requests that reach the server sequentially are processed regardless of when their forms opened.
A record change after display does not require renewed deletion confirmation.
Existing validation, permissions, and relationship rules still apply to each request.

Concurrent conflicting requests must produce a result equivalent to processing them in some sequential order.
Concurrency alone does not require rejection; both requests may succeed when that order permits both operations.
The first version does not choose pessimistic or optimistic locking; coordination mechanisms remain implementation decisions.

Each save replaces all editable data submitted by its form, without merging changes from different clients.
A later save may therefore overwrite an earlier change with values from an older form.
Dish details and the entire ingredient list remain subject to the all-or-nothing saving rule.

When a Profile save includes personal data and a password change, the system saves both together or neither.
The system checks the current password against the password in effect when it processes the change.
If that check fails, the system rejects the entire Profile save and explains the failure.

Saving changes to a deleted record fails and does not restore or recreate that record.
The system rejects adding an ingredient whose product has already been deleted.
The system rejects adding a recipe whose dish has already been deleted.
These checks apply when processing the request, regardless of what the open form displays.

A deletion request for an already deleted record returns "Record not found".
The request does not change the original deletion time or retention period.
If the server rejects a request, the client explains the reason and preserves entered data until the form closes.
The client does not automatically resubmit the rejected request.
Users can correct or copy the preserved data.

### Related-record outcomes

The following outcomes follow from sequential processing and the existing relationship rules.
Each scenario assumes valid input and sufficient permissions, with no other requests involved.
For product-deletion scenarios, the product initially has no references, and the dish save would add one.
Processing order determines the result; simultaneous arrival does not guarantee a particular order.

| Competing operations | First operation in sequence | Required outcome |
| --- | --- | --- |
| Save a dish using a product; delete that product | Dish save | The dish save succeeds; product deletion fails because the ingredient list references it. |
| Save a dish using a product; delete that product | Product deletion | Product deletion succeeds; the dish save fails because the product is deleted. |
| Add a recipe; delete its dish | Recipe creation | Both operations succeed; dish deletion also soft-deletes the new recipe. |
| Add a recipe; delete its dish | Dish deletion | Dish deletion succeeds; recipe creation fails because the dish is deleted. |
| Edit a recipe; delete its dish | Recipe save | Both operations succeed; dish deletion also soft-deletes the edited recipe. |
| Edit a recipe; delete its dish | Dish deletion | Dish deletion succeeds; the recipe save fails because the recipe is deleted. |
| Create or rename products to the same available name | One product save | That save succeeds; the competing save fails because product names must remain unique. |

## Account identity

Administrators can change an Account's login after registration.
Administrative login changes use the same validation and normalization rules as registration.
Renaming preserves the Account identity, authorship, sessions, and original session deadlines.
Subsequent sign-in requires the new login.
The previous login becomes available immediately after successful renaming, without transferring Account data or authorship.
The system trims surrounding login whitespace before validation during registration and sign-in.
Registration stores and returns the login in lowercase.
The [customer requirements](../requirements.md#registration-and-sign-in) define login length, allowed characters, and case-insensitive comparison.
A deleted Account reserves its login until permanent deletion.
After permanent deletion, another Account may reuse the login without inheriting the previous Account's authorship.
See the [Account deletion decision](adr/0003-account-deletion-and-login-reuse.md) for retention and authorship rules.

## Account lifecycle

An Account has two states: active and deleted.
Users can delete their own Account, subject to the last-active-Administrator rule.
Users initiate deletion through the Profile, enter their current password, and explicitly confirm deletion.
Administrators can delete another user's Account under the Account retention and catalog preservation rules below.
User account deletion is soft: the system retains the account data, prevents sign-in, and hides the account from ordinary user lists.
Repeated deletion requests for an already deleted Account do not restart its retention period.

The first version supports no Account restoration and provides no restoration endpoint.
A deleted Account cannot sign in or receive a role change.

The Account retention period is 14 days (336 hours), measured from soft deletion.
Background cleanup may permanently delete an Account only after this retention period.
Administrators have no action to request early permanent deletion.
Delayed cleanup retains the deleted Account without enabling sign-in or restoration.
Permanent deletion removes the Account, its Profile, and its sign-in data.
Account retention and catalog retention have separate rules, although both periods currently last 14 days.

Deleting a user account preserves the products, dishes, and recipes created or last edited by that user.
The system rejects deletion or role changes that would leave no active Administrator account.
This protection also applies to concurrent requests and operator-driven role changes.
If two remaining Administrators concurrently delete their own Accounts, at most one deletion succeeds.
When deletion is rejected by this rule, the client explains that the last active Administrator cannot be deleted.
Rejecting deletion alone does not end the Account's sessions.

After soft or permanent deletion, the interface displays “Удалённый пользователь” instead of the author's or last editor's name or login.
After permanent deletion, preserved catalog records contain no personal data identifying the deleted author or last editor.
Catalog clears author and last-editor associations asynchronously after permanent Account deletion.
While this processing is delayed, the interface still displays “Удалённый пользователь”.
Clearing either association preserves the record and its last modification time, without assigning another author or last editor.

## Open decisions

The following decisions require further design work:

- Numeric representation and technical storage limits.
- Automatic refresh of nutritional values on open screens.
- Initial Administrator provisioning failures and coordination with ordinary registration, deferred by the owner to implementation design.
- Coordination mechanisms for concurrent catalog and Profile operations.
- Microservice coordination mechanisms for catalog deletion and permanent cleanup.
- Search patterns, input normalization, and live search for products and recipes.
- Recipe-list scope and whether list browsing replaces the original previous/next and post-deletion navigation rules.
- List refresh and position after catalog changes.
- Confirmation messages, cancellation behavior, and handling missing records beyond the existing request-rejection rules.
- Saving forms whose related data has not fully loaded.
