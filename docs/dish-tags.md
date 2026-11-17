# Dish tags

This document defines the first-version tag catalog based on the owner discussion of [issue #10](https://github.com/godlevsk1y/nomnom/issues/10).
The [first-version requirements](first-version.md) define the surrounding dish rules.

Each dish requires exactly one Category tag and exactly one Base tag.
Users cannot add, edit, or delete tags.
The dish catalog includes drinks, sauces, desserts, and preparations such as dough.

When adding or editing a dish, the user selects both tags.
The system displays tag explanations and requires both values.
It does not determine tags automatically from ingredients.

## Categories

Category describes the kind of dish, independent of meal timing and dietary properties.
The catalog uses the following names and explanations.

| Name | Explanation |
| --- | --- |
| Супы | Жидкие блюда, которые подают как суп, включая супы-пюре и холодные супы. |
| Салаты | Блюда из нарезанных или смешанных ингредиентов, которые подают как салат, включая фруктовые. |
| Закуски | Бутерброды и другие закуски, которые не относятся к более конкретной категории. |
| Основные блюда и гарниры | Каши, пельмени, котлеты и другие основные блюда или гарниры без более конкретной категории. |
| Выпечка | Изделия из теста, приготовленные выпеканием, включая сладкие. |
| Десерты | Сладкие готовые блюда, которые не относятся к выпечке, салатам, напиткам или соусам. |
| Соусы и заправки | Готовые смеси для дополнения или заправки других блюд. |
| Напитки | Приготовленные смеси или настои, предназначенные для питья. |
| Заготовки | Промежуточные результаты для приготовления других блюд, без собственной более конкретной категории. |
| Другое | Блюда, которым не подходит ни одна определённая категория. |

### Category selection

A more specific kind of dish takes precedence over a general purpose.
The owner confirmed these examples:

| Dish | Category | Reason |
| --- | --- | --- |
| Sweet pie | Выпечка | Baking defines its kind even when it is served as dessert. |
| Fruit salad | Салаты | Sweetness does not change its kind. |
| Sandwich | Закуски | A topping or filling accompanies ready-made bread. |
| Pelmeni | Основные блюда и гарниры | A filling is enclosed in dough without baking. |
| Raw dough | Заготовки | It is an intermediate result for another dish. |
| Finished sauce | Соусы и заправки | Its specific kind remains when another dish uses it. |

## Bases

Base describes the component that gives a dish its culinary identity.
That component need not have the greatest ingredient weight.
For example, water does not become the base of chicken soup because it weighs more than the chicken.
The catalog uses the following names and explanations.

| Name | Explanation |
| --- | --- |
| Мясо | Мясо и субпродукты животных, кроме птицы, рыбы и морепродуктов. |
| Птица | Мясо и субпродукты птицы. |
| Рыба и морепродукты | Рыба, моллюски, ракообразные и другие морепродукты. |
| Овощи | Овощи, картофель и зелень; бобовые и грибы имеют отдельные значения. |
| Грибы | Съедобные грибы. |
| Бобовые | Фасоль, горох, чечевица, нут, соя и продукты из них, включая тофу; арахис относится к орехам. |
| Крупы | Крупы, зерно и хлопья; мука и макаронные изделия имеют отдельные значения. |
| Макаронные изделия | Макароны, лапша и другие макаронные изделия, включая домашние. |
| Мука и тесто | Мука или тесто, когда именно они определяют блюдо, кроме макаронных изделий. |
| Молочные продукты | Молоко и продукты из молока животных, включая сыр, творог и йогурт; сливочное масло относится к жирам. |
| Яйца | Яйца, белки или желтки. |
| Фрукты и ягоды | Фрукты, ягоды и продукты из них, включая соки и сухофрукты; кокос относится к орехам. |
| Орехи и семена | Кулинарные орехи и семена, включая арахис и кокос, и продукты из них. |
| Масла и жиры | Растительные масла и животные жиры, включая сливочное масло, когда именно они определяют блюдо. |
| Чай | Чайные листья или травы, которые определяют чай либо травяной настой. |
| Кофе | Кофе и продукты из него. |
| Какао и шоколад | Какао или шоколад. |
| Другое | Нет подходящего значения или нельзя выделить одну определяющую основу. |

### Base selection

The user selects one base that characterizes the dish.
When several components characterize a dish equally and no single base can be identified, the user selects «Другое».
There is no separate mixed-base value.

| Dish | Base | Reason |
| --- | --- | --- |
| Chicken soup | Птица | Chicken characterizes the dish even when water has the greatest weight. |
| Homemade noodles | Макаронные изделия | The specific pasta value takes precedence over flour and dough. |
| A salad with equally defining chicken, cheese, and vegetables | Другое | No single component defines its base. |
| Sugar caramel | Другое | The catalog has no base value for sugar. |

## Fallback

Each tag type has its own value named «Другое».
For Category, use that value only when none of the defined categories fits the dish.
For Base, use it when no listed base fits or no single base characterizes the dish.
