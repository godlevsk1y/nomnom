using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Dishes;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Dishes.DishResponses;
using static CatalogService.IntegrationTests.Products.ProductResponses;

namespace CatalogService.IntegrationTests.Dishes.Queries;

public sealed class ListDishesTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Fact]
    public async Task Search_and_selected_categories_apply_together_in_name_and_id_order()
    {
        var product = await SeedProductAsync(factory, "Рис");
        factory.AuthService.Role = "Chef";
        var form = DishRequest(product.Id);
        var otherCategory = Guid.Parse("cc91a100-90c3-4f23-8e01-000000000002");
        var unselectedCategory = Guid.Parse("cc91a100-90c3-4f23-8e01-000000000003");
        var first = await SeedDishAsync(factory, form with { Name = "рис % суп" });
        var second = await SeedDishAsync(factory, form with { Name = "РИС % суп", CategoryId = otherCategory });
        var alphabeticallyEarlier = await SeedDishAsync(factory, form with { Name = "Ароматный рис %" });
        await SeedDishAsync(factory, form with { Name = "Рис %", CategoryId = unselectedCategory });
        await SeedDishAsync(factory, form with { Name = "Рис с грибами" });

        var url = $"/dishes?search=РИС%20%25&categoryIds={form.CategoryId}&categoryIds={otherCategory}";
        using var response = await _client.GetAsync(url, Cancellation);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var sameNameIds = new[] { first.Id, second.Id }.Order();
        (await ReadAsync<DishDto[]>(response)).Select(dish => dish.Id)
            .Should().Equal(sameNameIds.Prepend(alphabeticallyEarlier.Id));
    }

    [Fact]
    public async Task Chef_cannot_write_after_role_change_and_anonymous_requests_are_rejected()
    {
        var product = await SeedProductAsync(factory, "Рис");
        var form = DishRequest(product.Id);
        var dish = await SeedDishAsync(factory, form);
        using var list = await _client.GetAsync("/dishes", Cancellation);
        list.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadAsync<DishDto[]>(list)).Should().ContainSingle(item => item.Id == dish.Id);

        factory.AuthService.Role = "Chef";
        using var create = await _client.PostAsJsonAsync("/dishes", form, Cancellation);
        using var update = await _client.PutAsJsonAsync($"/dishes/{dish.Id}", form, Cancellation);
        using var delete = await _client.DeleteAsync($"/dishes/{dish.Id}", Cancellation);
        new[] { create.StatusCode, update.StatusCode, delete.StatusCode }.Should()
            .OnlyContain(status => status == HttpStatusCode.Forbidden);

        using var anonymous = factory.CreateClient();
        using var unauthorized = await anonymous.GetAsync($"/dishes/{dish.Id}", Cancellation);
        unauthorized.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
