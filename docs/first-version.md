# First version

This document records the first-version requirements confirmed by the owner.
It refines the [initial customer requirements](../requirements.md).
Requirements from the documents listed under Additional Source Documents in requirements.md take precedence over conflicting decisions here.
The remaining decisions are listed at the end.

## Purpose and application

NomNom provides one shared catalog with a user account system.
The client is a WPF application.
Multiple WPF clients can work with the shared catalog concurrently.
The backend uses microservices to practise production development of a working distributed system.
Each microservice owns its data; see [the architecture decision](adr/0001-wpf-client-and-microservice-backend.md).

## Catalog operations

Products, dishes, and recipes each support adding, editing, soft deletion, and viewing.

## Fields

A product requires a name and protein, fat, and carbohydrate values per 100 g of product.
Each product describes food in a specific state; dry rice and cooked rice are different products.
A dish has a name, category, base, yield, photo, and ingredient list.
A dish photo is optional.
Category and base are two tag types in one shared tag catalog.
A dish requires exactly one Category tag and exactly one Base tag.
Category describes the kind of dish, such as soup.
Base describes the main component of a dish, such as meat.
The first version provides predefined tags; users cannot add, edit, or delete them.
Yield is the mass of the finished dish in grams.
A recipe has a name, preparation text, and a link to its dish.

## Numeric input

Ingredient weights and dish yields use grams, allow at most two decimal places, and must be greater than zero.
Product protein, fat, and carbohydrate values use grams per 100 g and allow at most two decimal places.
Each nutrient value must be between 0 and 100, inclusive.
The sum of protein, fat, and carbohydrate values must not exceed 100 g per 100 g of product.

## Nutrition calculations

The system calculates the total protein, fat, and carbohydrate content of a dish from its ingredients.
The system also calculates calorie content from protein, fat, and carbohydrate values.
Calorie content in kilocalories equals four times protein grams, plus nine times fat grams, plus four times carbohydrate grams.
The first version assumes that preparation may change dish weight but preserves the total protein, fat, and carbohydrate content of its ingredients.
The calculation does not model nutrient losses or separate energy contributions from alcohol, fibre, or other components outside these three nutrient fields.
Changes to a product's nutrient values update the nutrient and calorie values of existing dishes that use that product.
This update may be delayed; the application may display previous values until recalculation completes, without a pending-update indicator.

## Relationships

A dish has an ingredient list.
Each ingredient identifies a product and its weight in that dish.
A dish can have no recipes, one recipe, or several recipes.
Users can add a recipe to a dish that already has recipes.
Each recipe belongs to one dish.
All recipes of a dish share its ingredient list and yield.
Variants with different products or ingredient weights are separate dishes; recipes describe alternative preparation instructions for the same composition.
Editing an existing dish's ingredient list preserves the dish and its linked recipes; recipe texts remain unchanged.

## Ingredient list rules

A dish must have at least one ingredient when added or edited.
Each product can appear at most once in a dish's ingredient list.
The system saves dish details and the entire ingredient list together when adding or editing a dish.
If saving fails, the system applies none of those changes.

## Catalog deletion

Soft deletion retains a record but hides it from ordinary lists and search.
Soft deletion hides a dish and its ingredient list together.
The system rejects product deletion while any dish's ingredient list references the product, including soft-deleted dishes.
Soft deletion of a dish also soft-deletes its recipes.
The first version does not support restoring soft-deleted records.
The retention period for each soft-deleted record is 14 days, starting at its soft deletion.
A background process deletes soft-deleted records permanently after the retention period.

## User permissions

Users must register and sign in before accessing the shared dish catalog.
All signed-in users can view the shared dish catalog.
The system has exactly three roles: Administrator, Manager, and Chef.
New accounts receive the Chef role by default.
The [customer role permissions](../requirements.md#role-permissions) govern access to catalog operations and user administration.
Administrators and Chefs can edit or delete any dish, regardless of its author.
Administrators and Chefs can view, add, edit, and delete any recipe.
Managers can only view dishes and recipes and can view, add, edit, and delete products.
Chefs can only view products.

## User account deletion

User account deletion is soft: the system retains the account data, prevents sign-in, and hides the account from ordinary user lists.
Deleting a user account preserves the dishes and recipes created by that user.
The system rejects deletion or role changes that would leave no active Administrator account.

## Open decisions

The following decisions require further design work:

- Microservice responsibilities and interactions.
- Calculation precision, rounding rules, and whether to display nutrition per 100 g of the finished dish.
- The predefined tag set.
- Maximum acceptable delay and failure handling for dish nutrition updates after product changes.
- User account retention, restoration, and the display of authorship after account deletion.
- Session behavior, access revocation, and initial Administrator provisioning.
- Behavior when multiple clients edit or delete related records concurrently.
- Coordination of deletion across microservices and dependency handling during physical cleanup.
- Detailed search, filter, confirmation, and navigation behavior from the initial customer requirements.
