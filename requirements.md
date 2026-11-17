# Culinary Information System Requirements

This document contains the initial customer requirements.
The [first-version requirements](docs/first-version.md) record later decisions and take precedence where the documents differ.

## System Purpose

NomNom stores a catalog of dishes, their ingredient lists, photos, and recipes. Users find dishes, view ingredients, add dishes, and manage recipes.

## Core Data

- **Dish**: name, category, base, yield, and photo.
- **Category**: a group of dishes used for browsing and filtering.
- **Product**: a catalog item that users select for a dish's ingredient list.
- **Ingredient**: a product and its weight in a specific dish. Ingredients form the dish's ingredient list.
- **Recipe**: text that describes how to prepare a dish. The system stores recipes separately from ingredient lists.

## Functional Requirements

1. **Browse the catalog.** The system displays dish details and photos.
2. **Search and filter.** Users select one or more categories. As users type, the system searches dish names while applying the category filter.
3. **View an ingredient list.** Users open the ingredient list for a selected dish. The system displays the dish name, products, and weight of each ingredient.
4. **Add a dish.** Users enter details, select a category, add a photo, and build an ingredient list from the product catalog. The system displays the selected photo and lets users remove an ingredient added by mistake before saving.
5. **Delete a dish.** The system requests confirmation before deleting the selected dish. After confirmation, the system deletes the dish and its ingredient list.
6. **View recipes.** The system displays the dish name, ingredient list, and preparation instructions. Users navigate to the previous or next entry.
7. **Add a recipe.** Users select a dish without a recipe and enter preparation instructions.
8. **Edit and delete a recipe.** Users edit the recipe text or delete the recipe. The system requests confirmation for each action.

## Core Rules

- The system saves a new dish only with a nonempty ingredient list.
- The system saves the dish details and the entire ingredient list together, or saves neither.
- A product cannot appear more than once in a dish's ingredient list. The system displays a message when users try to add a duplicate.
- The system validates numeric fields before saving.
- A dish can exist without a recipe. A dish can have multiple recipes.
- After deleting a recipe, the system displays the next entry. If users delete the last entry, the system displays the first.
