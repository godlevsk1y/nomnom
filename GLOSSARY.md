# NomNom

NomNom is a shared culinary catalog of products, dishes, and recipes.

## Language

**User**:
A person who uses NomNom through an Account.

**Account**:
A User's identity in NomNom, comprising a login, password, role, and state.

**Profile**:
An Account's personal data: first name, last name, patronymic, birth date, phone number, and address.

**Product**:
A catalog item describing a food in a specific state, used in a dish's ingredient list.
The product name distinguishes states of the same food, such as dry rice and cooked rice.

**Ingredient**:
A product and its weight in grams in a specific dish.

**Dish**:
A culinary catalog entry describing food or drink, with one ingredient list and yield shared by all its recipes.
Variants with different products or ingredient weights are separate dishes.

**Dish photo**:
An optional image belonging to one dish, never shared with another dish.

**Author**:
The user who created a product, dish, or recipe.
Editing a record or deleting its author's Account never transfers authorship.

**Last editor**:
The user who most recently saved a product, dish, or recipe.

**Administrator**:
A user role with permission to manage all catalog content and Accounts of every role, including other Administrators.

**Manager**:
A user role with permission to manage products and dishes and view recipes.

**Chef**:
A user role with permission to view dishes, their ingredient lists, and recipes.
_Avoid_: Cook

**Tag**:
A classification label for a dish.
Category and Base are distinct kinds of tag.

**Category**:
A tag describing the kind of dish, such as soup.
Meal timing and dietary properties do not define its category.

**Base**:
A tag identifying one component that gives a dish its culinary identity, or «Другое» when no single listed component does.
That component need not have the greatest ingredient weight.

**Yield**:
The mass of a finished dish, measured in grams.

**Nutritional value**:
The protein, fat, carbohydrate, and calorie content of a product or dish, stated for a specified mass.

**Calorie content**:
The energy value of a product or dish, expressed in kilocalories.

**Recipe**:
A named set of preparation instructions for one dish, using that dish's ingredient list and yield.
