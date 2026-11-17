# First version

This document records the first-version requirements confirmed by the owner.
It refines the [initial customer requirements](../requirements.md) and takes precedence where the two documents differ.
The remaining decisions are listed at the end.

## Purpose and application

NomNom provides one shared catalog without a user account system.
The client is a WPF application.
The backend uses microservices to practise production development of a working distributed system.
Each microservice owns its data; see [the architecture decision](adr/0001-wpf-client-and-microservice-backend.md).

## Catalog operations

Products, dishes, and recipes each support adding, editing, soft deletion, and viewing.

## Fields

A product requires a name and protein, fat, and carbohydrate values per 100 g of product.
A dish has a name, category, base, yield, photo, and ingredient list.
Category and base are two tag types in one shared tag catalog.
The first version provides predefined tags; users cannot add, edit, or delete them.
Yield is the mass of the finished dish in grams.
A recipe has a name, preparation text, and a link to its dish.

## Nutrition calculations

The system calculates the total protein, fat, and carbohydrate content of a dish from its ingredients.
The system also calculates calorie content from protein, fat, and carbohydrate values.

## Relationships

A dish has an ingredient list.
Each ingredient identifies a product and its weight in that dish.
A dish can have no recipes, one recipe, or several recipes.
Each recipe belongs to one dish.

## Ingredient list rules

A dish must have at least one ingredient when added or edited.
Each product can appear at most once in a dish's ingredient list.
The system saves dish details and the entire ingredient list together when adding or editing a dish.
If saving fails, the system applies none of those changes.

## Deletion

Soft deletion retains a record but hides it from ordinary lists and search.
Soft deletion hides a dish and its ingredient list together.
The system rejects product deletion while the product appears in any dish that is not soft-deleted.
Soft deletion of a dish also soft-deletes its recipes.
The first version does not support restoring soft-deleted records.
The retention period for each soft-deleted record is 14 days, starting at its soft deletion.
A background process deletes soft-deleted records permanently after the retention period.

## Open decisions

The following decisions require further design work:

- Microservice responsibilities and interactions.
- Units, precision, and allowed ranges for product nutrient values.
- Calorie calculation factors, calculation precision, and rounding rules.
- The predefined tag set, the number of tags allowed per type, and whether tags are required.
- Whether changes to a product's nutrient values automatically update existing dishes.
- Whether a dish photo is required.
- Coordination of deletion across microservices and dependency handling during physical cleanup.
- Detailed search, filter, confirmation, and navigation behavior from the initial customer requirements.
