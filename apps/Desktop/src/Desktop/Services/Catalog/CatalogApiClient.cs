using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using CatalogService.Contracts.Dishes;
using CatalogService.Contracts.Products;
using CatalogService.Contracts.Recipes;
using Desktop.Services.Http;

namespace Desktop.Services.Catalog;

internal sealed class CatalogApiClient(HttpClient httpClient, ApiSession session)
{
    private const string InvalidResponse = "Служба каталога вернула неожиданный ответ. Повторите попытку позже.";
    private const string ServiceUnavailable = "Не удалось связаться со службой каталога. Повторите попытку позже.";

    private readonly ApiClient _api = new(httpClient, InvalidResponse, ServiceUnavailable);

    public Task RefreshRoleAsync() => session.RefreshRoleAsync();

    public async Task<DishDto[]> ListDishesAsync(string search, IReadOnlyList<Guid> categoryIds)
    {
        var query = categoryIds.Select(id => $"categoryIds={id}").ToList();
        if (search.Length > 0)
            query.Add($"search={Uri.EscapeDataString(search)}");

        var path = query.Count == 0 ? "dishes" : $"dishes?{string.Join('&', query)}";
        using var request = session.CreateRequest(HttpMethod.Get, path);
        var dishes = await SendAsync<DishDto[]>(request, HttpStatusCode.OK);
        if (dishes.Any(dish => !IsValidDish(dish)))
            throw new ApiException(InvalidResponse);

        return dishes;
    }

    public async Task<DishDetailsDto> GetDishAsync(Guid id)
    {
        using var request = session.CreateRequest(HttpMethod.Get, $"dishes/{id}");
        var dish = await SendAsync<DishDetailsDto>(request, HttpStatusCode.OK);
        if (!IsValidDish(dish) || dish.Id != id || dish.Ingredients is null ||
            dish.Ingredients.Any(ingredient => ingredient is null))
            throw new ApiException(InvalidResponse);

        return dish;
    }

    public async Task<DishTagsDto> ListDishTagsAsync()
    {
        using var request = session.CreateRequest(HttpMethod.Get, "dishes/tags");
        var tags = await SendAsync<DishTagsDto>(request, HttpStatusCode.OK);
        if (!AreValidTags(tags.Categories) || !AreValidTags(tags.Bases))
            throw new ApiException(InvalidResponse);

        return tags;
    }

    public async Task<DishDto> CreateDishAsync(SaveDishRequest dish)
    {
        using var request = session.CreateRequest(HttpMethod.Post, "dishes");
        request.Content = JsonContent.Create(dish);
        return await ReadDishAsync(request, HttpStatusCode.Created);
    }

    public async Task<DishDto> UpdateDishAsync(Guid id, SaveDishRequest dish)
    {
        using var request = session.CreateRequest(HttpMethod.Put, $"dishes/{id}");
        request.Content = JsonContent.Create(dish);
        return await ReadDishAsync(request, HttpStatusCode.OK, id);
    }

    public async Task DeleteDishAsync(Guid id)
    {
        using var request = session.CreateRequest(HttpMethod.Delete, $"dishes/{id}");
        var result = await SendAsync<DeleteDishResponse>(request, HttpStatusCode.OK);
        if (result.Id != id || !result.Deleted)
            throw new ApiException(InvalidResponse);
    }

    public async Task<RecipeListItemDto[]> ListRecipesAsync(string search)
    {
        var path = search.Length == 0 ? "recipes" : $"recipes?search={Uri.EscapeDataString(search)}";
        using var request = session.CreateRequest(HttpMethod.Get, path);
        var recipes = await SendAsync<RecipeListItemDto[]>(request, HttpStatusCode.OK);
        if (recipes.Any(recipe => recipe is null || recipe.Id == Guid.Empty || recipe.DishId == Guid.Empty ||
            string.IsNullOrWhiteSpace(recipe.Name) || string.IsNullOrWhiteSpace(recipe.DishName)))
            throw new ApiException(InvalidResponse);

        return recipes;
    }

    public async Task<RecipeDetailsDto> GetRecipeAsync(Guid id)
    {
        using var request = session.CreateRequest(HttpMethod.Get, $"recipes/{id}");
        var recipe = await SendAsync<RecipeDetailsDto>(request, HttpStatusCode.OK);
        if (!IsValidRecipe(recipe) || recipe.Id != id || string.IsNullOrWhiteSpace(recipe.DishName) ||
            recipe.YieldGrams <= 0 || recipe.Ingredients is null || recipe.Ingredients.Any(ingredient => ingredient is null))
            throw new ApiException(InvalidResponse);

        return recipe;
    }

    public async Task<RecipeDto> CreateRecipeAsync(CreateRecipeRequest recipe)
    {
        using var request = session.CreateRequest(HttpMethod.Post, "recipes");
        request.Content = JsonContent.Create(recipe);
        return await ReadSavedRecipeAsync(request, HttpStatusCode.Created, recipe.DishId);
    }

    public async Task<RecipeDto> UpdateRecipeAsync(Guid id, Guid dishId, SaveRecipeRequest recipe)
    {
        using var request = session.CreateRequest(HttpMethod.Put, $"recipes/{id}");
        request.Content = JsonContent.Create(recipe);
        return await ReadSavedRecipeAsync(request, HttpStatusCode.OK, dishId, id);
    }

    public async Task DeleteRecipeAsync(Guid id)
    {
        using var request = session.CreateRequest(HttpMethod.Delete, $"recipes/{id}");
        var result = await SendAsync<DeleteRecipeResponse>(request, HttpStatusCode.OK);
        if (result.Id != id || !result.Deleted)
            throw new ApiException(InvalidResponse);
    }

    public async Task<ProductDto[]> ListProductsAsync(string search)
    {
        var path = string.IsNullOrEmpty(search) ? "products" : $"products?search={Uri.EscapeDataString(search)}";
        using var request = session.CreateRequest(HttpMethod.Get, path);
        var products = await SendAsync<ProductDto[]>(request, HttpStatusCode.OK);
        if (products.Any(product => !IsValidProduct(product)))
            throw new ApiException(InvalidResponse);

        return products;
    }

    public async Task<ProductDto> GetProductAsync(Guid id)
    {
        using var request = session.CreateRequest(HttpMethod.Get, $"products/{id}");
        return await ReadProductAsync(request, HttpStatusCode.OK, id);
    }

    public async Task<ProductDto> CreateProductAsync(SaveProductRequest product)
    {
        using var request = session.CreateRequest(HttpMethod.Post, "products");
        request.Content = JsonContent.Create(product);
        return await ReadProductAsync(request, HttpStatusCode.Created);
    }

    public async Task<ProductDto> UpdateProductAsync(Guid id, SaveProductRequest product)
    {
        using var request = session.CreateRequest(HttpMethod.Put, $"products/{id}");
        request.Content = JsonContent.Create(product);
        return await ReadProductAsync(request, HttpStatusCode.OK, id);
    }

    public async Task DeleteProductAsync(Guid id)
    {
        using var request = session.CreateRequest(HttpMethod.Delete, $"products/{id}");
        var result = await SendAsync<DeleteProductResponse>(request, HttpStatusCode.OK);
        if (result.Id != id || !result.Deleted)
            throw new ApiException(InvalidResponse);
    }

    private async Task<DishDto> ReadDishAsync(
        HttpRequestMessage request, HttpStatusCode status, Guid? expectedId = null)
    {
        var dish = await SendAsync<DishDto>(request, status);
        if (!IsValidDish(dish) || (expectedId.HasValue && dish.Id != expectedId.Value))
            throw new ApiException(InvalidResponse);

        return dish;
    }

    private async Task<ProductDto> ReadProductAsync(
        HttpRequestMessage request, HttpStatusCode status, Guid? expectedId = null)
    {
        var product = await SendAsync<ProductDto>(request, status);
        if (!IsValidProduct(product) || (expectedId.HasValue && product.Id != expectedId.Value))
            throw new ApiException(InvalidResponse);

        return product;
    }

    private Task<T> SendAsync<T>(HttpRequestMessage request, HttpStatusCode status) where T : class =>
        session.SendAsync<T>(_api, request, status);

    private async Task<RecipeDto> ReadSavedRecipeAsync(
        HttpRequestMessage request, HttpStatusCode status, Guid dishId, Guid? expectedId = null)
    {
        var recipe = await SendAsync<RecipeDto>(request, status);
        if (!IsValidRecipe(recipe) || recipe.DishId != dishId || (expectedId.HasValue && recipe.Id != expectedId.Value))
            throw new ApiException(InvalidResponse);

        return recipe;
    }

    private static bool IsValidRecipe(RecipeDto recipe) =>
        recipe.Id != Guid.Empty && recipe.DishId != Guid.Empty &&
        !string.IsNullOrWhiteSpace(recipe.Name) && !string.IsNullOrWhiteSpace(recipe.PreparationText);

    private static bool IsValidProduct(ProductDto? product) =>
        product is not null && product.Id != Guid.Empty && !string.IsNullOrWhiteSpace(product.Name);

    private static bool IsValidDish(DishDto? dish) =>
        dish is not null && dish.Id != Guid.Empty && !string.IsNullOrWhiteSpace(dish.Name);

    private static bool AreValidTags(DishTagDto[]? tags) =>
        tags is not null && tags.All(tag =>
            tag is not null && tag.Id != Guid.Empty && !string.IsNullOrWhiteSpace(tag.Name));
}
