using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Dishes;
using CatalogService.Contracts.Products;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Dishes.DishResponses;
using static CatalogService.IntegrationTests.Products.ProductResponses;

namespace CatalogService.IntegrationTests.Dishes.Queries;

public sealed class GetDishDetailsTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Fact]
    public async Task Chef_reads_dish_ingredients_and_current_nutrition()
    {
        var product = await SeedProductAsync(factory, "Рис");
        var created = await SeedDishAsync(factory, DishRequest(product.Id));

        factory.AuthService.Role = "Chef";
        var dish = await GetDishAsync(_client, created.Id);
        factory.AuthService.Role = "Manager";
        using var updated = await _client.PutAsJsonAsync($"/products/{product.Id}",
            new SaveProductRequest(product.Name, 10m, 0m, 0m), Cancellation);
        factory.AuthService.Role = "Chef";
        var reread = await GetDishAsync(_client, created.Id);

        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        dish.Ingredients.Should().Equal(new IngredientDto(product.Id, "Рис", 30m));
        dish.Nutrition!.Total.Protein.Should().Be(2.13m);
        dish.Nutrition.Per100Grams.Protein.Should().Be(1.77m);
        reread.Nutrition!.Total.Should().Be(new NutritionValuesDto(3m, 0m, 0m, 12m));
        reread.Nutrition.Per100Grams.Should().Be(new NutritionValuesDto(2.49m, 0m, 0m, 9.98m));
    }

    [Theory]
    [InlineData(49, 0.01, 3, 1, 0, 0.02, 0.16, 0.65)]
    [InlineData(49, 0.01, 1, 2, 0.01, 0.04, 0.98, 3.92)]
    [InlineData(1.25, 0.10, 1, 1, 0, 0.01, 0.13, 0.50)]
    [InlineData(0.01, 0.01, 0.01, 1, 0, 0, 0.01, 0.04)]
    [InlineData(100, 100, 50, 1, 100, 400, 200, 800)]
    public async Task Nutrition_rounds_only_final_values(double protein, double weight, double yield, int productCount,
        double totalProtein, double totalCalories, double proteinPer100, double caloriesPer100)
    {
        var ingredients = new List<SaveIngredientRequest>();
        for (var index = 0; index < productCount; index++)
        {
            var product = await SeedProductAsync(factory, $"Продукт {index}", (decimal)protein);
            ingredients.Add(new SaveIngredientRequest(product.Id, (decimal)weight));
        }

        var created = await SeedDishAsync(factory, DishRequest(ingredients[0].ProductId) with
        {
            YieldGrams = (decimal)yield,
            Ingredients = ingredients.ToArray(),
        });

        var dish = await GetDishAsync(_client, created.Id);
        dish.Nutrition!.Total.Should().Be(new NutritionValuesDto((decimal)totalProtein, 0m, 0m, (decimal)totalCalories));
        dish.Nutrition.Per100Grams.Should().Be(
            new NutritionValuesDto((decimal)proteinPer100, 0m, 0m, (decimal)caloriesPer100));
    }

    [Fact]
    public async Task Calculation_overflow_returns_dish_details_with_an_explanation()
    {
        var product = await SeedProductAsync(factory, "Курица", 49m);
        var created = await SeedDishAsync(factory, DishRequest(product.Id) with
        {
            Ingredients = [new(product.Id, decimal.MaxValue)],
        });

        var dish = await GetDishAsync(_client, created.Id);

        dish.Ingredients.Should().Equal(new IngredientDto(product.Id, product.Name, decimal.MaxValue));
        dish.Nutrition.Should().BeNull();
        dish.NutritionError.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Nutrition_with_large_masses_rounds_down_just_below_half_a_hundredth()
    {
        var product = await SeedProductAsync(factory, "Курица", 1m);
        var created = await SeedDishAsync(factory, DishRequest(product.Id) with
        {
            YieldGrams = 200_000_000_000_000_000_000_000_000.01m,
            Ingredients = [new(product.Id, 1_000_000_000_000_000_000_000_000m)],
        });

        var dish = await GetDishAsync(_client, created.Id);

        dish.Nutrition!.Per100Grams.Protein.Should().Be(0m);
    }

    [Fact]
    public async Task Read_during_an_update_uses_one_dish_composition()
    {
        var product = await SeedProductAsync(factory, "Рис", 10m);
        var first = DishRequest(product.Id) with { YieldGrams = 50m, Ingredients = [new(product.Id, 100m)] };
        var second = first with { YieldGrams = 200m, Ingredients = [new(product.Id, 300m)] };
        var created = await SeedDishAsync(factory, first);
        factory.AuthService.Role = "Manager";
        var reads = new List<DishDetailsDto>();

        for (var index = 0; index < 8; index++)
        {
            var form = index % 2 == 0 ? second : first;
            var update = _client.PutAsJsonAsync($"/dishes/{created.Id}", form, Cancellation);
            var read = GetDishAsync(_client, created.Id);
            using var saved = await update;
            saved.StatusCode.Should().Be(HttpStatusCode.OK);
            reads.Add(await read);
        }

        var firstState = (50m, 100m, 10m, 20m);
        var secondState = (200m, 300m, 30m, 15m);
        reads.Select(dish => (dish.YieldGrams, dish.Ingredients.Single().WeightGrams,
            dish.Nutrition!.Total.Protein, dish.Nutrition.Per100Grams.Protein))
            .Should().OnlyContain(state => state.Equals(firstState) || state.Equals(secondState));
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
