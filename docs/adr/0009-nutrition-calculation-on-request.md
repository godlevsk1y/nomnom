# Nutrition calculation on request

Catalog calculates dish nutrition when a dish is requested, using saved product values, the dish's ingredient list, and yield.
Each response uses inputs that existed together in one consistent catalog state, including during concurrent changes.
The owner chose this approach because Catalog owns all calculation inputs, avoiding background updates and separately maintained nutrition results.
This places calculation work on reads and replaces the earlier delayed-recalculation requirement, its 60-second deadline, and silent use of previous results after calculation failures.

The owner confirmed this change during the [model-readiness discussion](https://github.com/godlevsk1y/nomnom/issues/16).
