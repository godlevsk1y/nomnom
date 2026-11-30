using System.Net;
using System.Net.Http.Json;
using CatalogService.Contracts.Recipes;
using FluentAssertions;
using Xunit;
using static CatalogService.IntegrationTests.Products.ProductResponses;
using static CatalogService.IntegrationTests.Recipes.RecipeResponses;

namespace CatalogService.IntegrationTests.Recipes;

public sealed class RecipeAccessTests(CatalogServiceTestWebFactory factory)
    : IClassFixture<CatalogServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateSignedInClient();

    [Theory]
    [InlineData("Administrator")]
    [InlineData("Chef")]
    [InlineData("Manager")]
    public async Task Every_signed_in_role_can_read_recipes(string role)
    {
        var dishId = await SeedDishForRecipeAsync(factory);
        var recipe = await SeedRecipeAsync(factory, dishId);
        factory.AuthService.Role = role;
        using var details = await _client.GetAsync($"{RecipesUrl}/{recipe.Id}", Cancellation);
        using var list = await _client.GetAsync(RecipesUrl, Cancellation);

        details.StatusCode.Should().Be(HttpStatusCode.OK);
        list.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("GET", "", HttpStatusCode.OK)]
    [InlineData("GET", "/id", HttpStatusCode.OK)]
    [InlineData("POST", "", HttpStatusCode.Forbidden)]
    [InlineData("PUT", "/id", HttpStatusCode.Forbidden)]
    [InlineData("DELETE", "/id", HttpStatusCode.Forbidden)]
    public async Task Recipe_access_uses_the_current_session_and_role(
        string method, string path, HttpStatusCode managerStatus)
    {
        var dishId = await SeedDishForRecipeAsync(factory);
        factory.AuthService.Role = "Chef";
        var recipe = await SeedRecipeAsync(factory, dishId);

        var url = RecipesUrl + path.Replace("id", recipe.Id.ToString());
        using var previouslyAllowed = await _client.GetAsync($"{RecipesUrl}/{recipe.Id}", Cancellation);
        previouslyAllowed.StatusCode.Should().Be(HttpStatusCode.OK);

        using var anonymous = factory.CreateClient();
        using var rejected = factory.CreateSignedInClient(AuthServiceDouble.RejectedToken);
        factory.AuthService.Role = "Manager";
        using var managerResponse = await SendAsync(_client);
        using var anonymousResponse = await SendAsync(anonymous);
        using var rejectedResponse = await SendAsync(rejected);

        if (managerStatus == HttpStatusCode.Forbidden)
        {
            await AssertErrorAsync(managerResponse, managerStatus, "access.forbidden");
            managerResponse.Headers.GetValues("X-Current-Role").Should().Equal("Manager");
        }
        else
        {
            managerResponse.StatusCode.Should().Be(managerStatus);
        }

        foreach (var denied in new[] { anonymousResponse, rejectedResponse })
        {
            await AssertErrorAsync(denied, HttpStatusCode.Unauthorized, "session.invalid");
            denied.Headers.WwwAuthenticate.Should().ContainSingle(header => header.Scheme == "Bearer");
        }

        async Task<HttpResponseMessage> SendAsync(HttpClient client)
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), url);
            if (method is "POST" or "PUT")
            {
                request.Content = JsonContent.Create(new CreateRecipeRequest("Рис", "Сварить.", dishId));
            }

            return await client.SendAsync(request, Cancellation);
        }
    }

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }
}
