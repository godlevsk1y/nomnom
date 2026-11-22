# Culinary Information System Requirements

This document contains the customer requirements.
The [first-version requirements](docs/first-version.md) refine the remaining initial requirements.

## System Purpose

NomNom stores a catalog of dishes, their ingredient lists, photos, and recipes. Users find dishes, view ingredients, add dishes, and manage recipes.

## Core Data

- **Dish**: name, category, base, yield, and photo.
- **Category**: a group of dishes used for browsing and filtering.
- **Product**: a catalog item with a name and protein, fat, and carbohydrate values per 100 g of product. Users select products for a dish's ingredient list.
- **Ingredient**: a product and its weight in a specific dish. Ingredients form the dish's ingredient list.
- **Recipe**: text that describes how to prepare a dish. The system stores recipes separately from ingredient lists.
- **User**: a person who uses NomNom through an Account.
- **Account**: a User's identity in NomNom, comprising a login, password, role, and state.
- **Profile**: an Account's personal data: first name, last name, patronymic, birth date, phone number, and address.
- **Role**: a set of permissions that determines which actions a user can perform.

## Functional Requirements

1. **Browse the catalog.** The system displays dish details and photos.
2. **Search and filter.** Users can search dish, product, and recipe names in their respective lists. As users type in the dish search, the system applies the selected category filter. A dish must match the search and any selected category; selecting no categories includes all categories.
3. **View an ingredient list.** Users open the ingredient list for a selected dish. The system displays the dish name, products, and weight of each ingredient.
4. **Add a dish.** Users enter details, select a category, add a photo, and build an ingredient list from the product catalog. The system displays the selected photo and lets users remove an ingredient added by mistake before saving.
5. **Delete a dish.** The system requests confirmation before deleting the selected dish. After confirmation, the system deletes the dish and its ingredient list.
6. **View recipes.** Users open a recipe from a list and return to that list with Back. The system displays the dish name, ingredient list, and preparation instructions. The original previous/next navigation remains subject to clarification in the [first-version requirements](docs/first-version.md#recipe-browsing).
7. **Add a recipe.** Users select a dish without a recipe and enter preparation instructions.
8. **Edit and delete a recipe.** Users edit the recipe text or delete the recipe. The system requests confirmation for each action.
9. **Browse products.** The system displays product names and their protein, fat, and carbohydrate values.
10. **Add a product.** Users enter the product name and nutrient values. After saving, the product appears in the product list.
11. **Delete a product.** Users select a product, and the system requests confirmation before deletion. If no product is selected, the system asks users to select one. After deletion, the system refreshes the list and removes the product from it.

## Core Rules

- The system saves a new dish only with a nonempty ingredient list.
- The system saves the dish details and the entire ingredient list together, or saves neither.
- A product cannot appear more than once in a dish's ingredient list. The system displays a message when users try to add a duplicate.
- The system validates numeric fields before saving.
- A dish can exist without a recipe. A dish can have multiple recipes.
- After deleting a recipe, the system displays the next entry. If users delete the last entry, the system displays the first.
- The system rejects deletion of a product while any dish's ingredient list references it.

## Registration and Sign-in

- Registration and sign-in are required before users can access the catalog.
- Users can open registration from the sign-in screen.
- Registration requires a first name, last name, login, password, and password confirmation. All five fields are mandatory.
- Each login must be unique. The system rejects a login already used by another account and explains the problem.
- A login must contain 5–50 characters: Latin letters, digits, `_`, `-`, or `.`.
- Login comparison ignores case during registration and sign-in; `Chef01` and `chef01` identify the same login.
- The system trims surrounding login whitespace before validation during registration and sign-in.
- Registration stores and returns the login in lowercase.
- Administrators can change an Account's login after registration.
- Administrative login changes use the same validation and normalization rules as registration.
- Renaming preserves the Account identity, authorship, and sessions; subsequent sign-in requires the new login.
- The previous login becomes available immediately after a successful rename, without transferring the original Account's data or authorship.
- A deleted Account reserves its login until permanent deletion.
- After permanent deletion, another Account may reuse the login without inheriting the previous Account's authorship.
- The system creates an account only after all registration checks pass.
- Registration accepts Chef (Шеф-повар) and Manager (Менеджер), with Chef as the default.
- Registration through the API cannot assign Administrator (Администратор).
- Users sign in with their login and password. Both fields are mandatory.
- If credentials are missing or incorrect, the system rejects sign-in and displays an explanation.
- After successful sign-in, the system opens the main screen and identifies the current user by name.
- Users can sign out. The system clears the current user's session and returns to the sign-in screen.

## Password Rules

- A password must contain at least six characters, including one uppercase letter, one digit, and one of these symbols: `! @ # $ % ^`.
- Password confirmation must match the password.
- The system applies these rules during registration and profile password changes.
- The system must not store passwords in plain text.
- Administrators can set a new Account password without knowing its current password; the new password must satisfy the existing password rules.
- Administrative responses never return passwords or password hashes.

## User Profile

- Signed-in users can view and edit their own profile.
- The profile displays the current user's first name, last name, patronymic, birth date, phone number, and address.
- First name and last name are mandatory. Patronymic, birth date, phone number, and address are optional.
- Users cannot change their role through their profile.
- When users open their profile, the system fills the profile fields with their current data.
- Password change fields remain hidden until users choose to change their password. The system then displays empty current-password, new-password, and confirmation fields.
- To change a password, users must fill all three password fields and supply the correct current password.
- The new password and its confirmation must pass the password rules before the system replaces the password.
- Users can save other profile changes without changing their password.
- After saving, the system updates the current user's profile. When users close the profile, the main screen displays their updated name.
- Users can delete their own Account through the Profile after entering their current password and explicitly confirming deletion.

## Role Permissions

The source documents and owner-confirmed clarifications define the following role permissions.
The interface hides actions forbidden by the role currently known to the client.
The server enforces current permissions independently of the interface; the [session requirements](docs/first-version.md#sessions-and-access) define stale-client behavior.

| Role | Dishes | Products | Recipes | User administration |
| --- | --- | --- | --- | --- |
| Administrator (Администратор) | View, add, edit, delete | View, add, edit, delete | View, add, edit, delete | Create, view, edit, delete Accounts of every role |
| Manager (Менеджер) | View only | View, add, edit, delete | View only | Not allowed |
| Chef (Шеф-повар) | View, add, edit, delete | View only | View, add, edit, delete | Not allowed |

These customer permissions take precedence over the first-version author-only restriction on dish editing and deletion.
Administrators and Chefs can edit or delete any dish, regardless of its author.
Administrators and Chefs can edit or delete any recipe, regardless of its author.
The owner confirmed exactly three roles: Administrator (Администратор), Manager (Менеджер), and Chef (Шеф-повар).
Cook (Повар) is not a separate role or an alternative name.
This clarification supersedes the source documents' reference to the Cook role.

## Account access and lifecycle

- Only Administrators can create, list, view, edit, and delete Accounts through the administrative API, including Accounts of other Administrators.
- Administrative editing includes Profile data, login, and role.
- Administrators manage Accounts in the WPF application's Users tab. The tab lists active Accounts by page, supports creating Accounts of any role, and opens the selected Account's details in place.
- The WPF editor displays the Account ID and allows changes to first name, last name, login, and role. Password replacement opens a separate dialog. Deletion requires confirmation.
- Administrative creation requires first name, last name, login, and password; it defaults to Chef and accepts any of the three roles.
- Administrative lists are paginated and support searching first name or last name; login search is outside this work.
- Deleted Accounts are unavailable through the administrative API, including lists, direct reads, and edits.
- Users of every role can edit their own Profile and change their own password under the same rules.
- During initial deployment, the system automatically creates the first Administrator when the database contains no Accounts.
- The operator supplies the first Administrator's first name, last name, login, and password through deployment settings.
- The system applies registration validation rules to those names, login, and password.
- Ordinary registration accepts Chef or Manager, with Chef as the default.
- Users can delete their own Account, subject to the last-active-Administrator rule.
- Administrators can delete another user's Account under the Account retention and catalog preservation rules below.
- User account deletion is soft: the system retains the account data, prevents sign-in, and hides the account from ordinary user lists.
- An Account has two states: active and deleted.
- The first version supports no Account restoration and provides no restoration endpoint.
- A deleted Account cannot sign in or receive a role change.
- Repeated deletion requests for an already deleted Account do not restart its retention period.
- The Account retention period is 14 days (336 hours), measured from soft deletion.
- Background cleanup may permanently delete an Account only after this retention period.
- Administrators have no action to request early permanent deletion.
- Delayed cleanup retains the deleted Account without enabling sign-in or restoration.
- Permanent deletion removes the Account, its Profile, and its sign-in data.
- Deleting a user account preserves the products, dishes, and recipes created or last edited by that user.
- After soft or permanent deletion, the interface displays “Удалённый пользователь” instead of the author's or last editor's name or login.
- After permanent deletion, preserved catalog records contain no personal data identifying the deleted author or last editor.
- The system clears references to the permanently deleted Account asynchronously and preserves each record's last modification time.
- The system rejects deletion or role changes that would leave no active Administrator account.
- This protection also applies to concurrent requests and operator-driven role changes.
- When deletion is rejected by this rule, the client explains that the last active Administrator cannot be deleted.
- Rejecting deletion alone does not end the Account's sessions.
