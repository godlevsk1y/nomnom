using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using CatalogService.Contracts.Dishes;
using CatalogService.Contracts.Products;
using Desktop.Models.Accounts;
using Desktop.Services.Authentication;
using Desktop.Services.Http;

namespace Desktop.Services.Catalog;

internal sealed class CatalogApiClient(
    HttpClient httpClient, AuthApiClient authApi, string token, CancellationToken sessionClosed)
{
    private const string InvalidResponse = "Служба каталога вернула неожиданный ответ. Повторите попытку позже.";
    private const string ServiceUnavailable = "Не удалось связаться со службой каталога. Повторите попытку позже.";

    private readonly ApiClient _api = new(httpClient, InvalidResponse, ServiceUnavailable);

    public event Action<string>? SessionEnded;
    public event Action<string>? RoleRefreshed;
    public event Action<string>? AccessMessageChanged;

    public async Task<DishDto[]> ListDishesAsync(string search, IReadOnlyList<Guid> categoryIds)
    {
        var query = categoryIds.Select(id => $"categoryIds={id}").ToList();
        if (search.Length > 0)
            query.Add($"search={Uri.EscapeDataString(search)}");

        var path = query.Count == 0 ? "dishes" : $"dishes?{string.Join('&', query)}";
        using var request = ApiClient.CreateAuthorizedRequest(HttpMethod.Get, path, token);
        var dishes = await SendAsync<DishDto[]>(request, HttpStatusCode.OK);
        if (dishes.Any(dish => !IsValidDish(dish)))
            throw new ApiException(InvalidResponse);

        return dishes;
    }

    public async Task<DishDetailsDto> GetDishAsync(Guid id)
    {
        using var request = ApiClient.CreateAuthorizedRequest(HttpMethod.Get, $"dishes/{id}", token);
        var dish = await SendAsync<DishDetailsDto>(request, HttpStatusCode.OK);
        if (!IsValidDish(dish) || dish.Id != id || dish.Ingredients is null ||
            dish.Ingredients.Any(ingredient => ingredient is null))
            throw new ApiException(InvalidResponse);

        return dish;
    }

    public async Task<DishTagsDto> ListDishTagsAsync()
    {
        using var request = ApiClient.CreateAuthorizedRequest(HttpMethod.Get, "dishes/tags", token);
        var tags = await SendAsync<DishTagsDto>(request, HttpStatusCode.OK);
        if (!AreValidTags(tags.Categories) || !AreValidTags(tags.Bases))
            throw new ApiException(InvalidResponse);

        return tags;
    }

    public async Task<DishDto> CreateDishAsync(SaveDishRequest dish)
    {
        using var request = ApiClient.CreateAuthorizedRequest(HttpMethod.Post, "dishes", token);
        request.Content = JsonContent.Create(dish);
        return await ReadDishAsync(request, HttpStatusCode.Created);
    }

    public async Task<DishDto> UpdateDishAsync(Guid id, SaveDishRequest dish)
    {
        using var request = ApiClient.CreateAuthorizedRequest(HttpMethod.Put, $"dishes/{id}", token);
        request.Content = JsonContent.Create(dish);
        return await ReadDishAsync(request, HttpStatusCode.OK, id);
    }

    public async Task DeleteDishAsync(Guid id)
    {
        using var request = ApiClient.CreateAuthorizedRequest(HttpMethod.Delete, $"dishes/{id}", token);
        var result = await SendAsync<DeleteDishResponse>(request, HttpStatusCode.OK);
        if (result.Id != id || !result.Deleted)
            throw new ApiException(InvalidResponse);
    }

    public async Task<ProductDto[]> ListProductsAsync(string search)
    {
        var path = string.IsNullOrEmpty(search) ? "products" : $"products?search={Uri.EscapeDataString(search)}";
        using var request = ApiClient.CreateAuthorizedRequest(HttpMethod.Get, path, token);
        var products = await SendAsync<ProductDto[]>(request, HttpStatusCode.OK);
        if (products.Any(product => !IsValidProduct(product)))
            throw new ApiException(InvalidResponse);

        return products;
    }

    public async Task<ProductDto> GetProductAsync(Guid id)
    {
        using var request = ApiClient.CreateAuthorizedRequest(HttpMethod.Get, $"products/{id}", token);
        return await ReadProductAsync(request, HttpStatusCode.OK, id);
    }

    public async Task<ProductDto> CreateProductAsync(SaveProductRequest product)
    {
        using var request = ApiClient.CreateAuthorizedRequest(HttpMethod.Post, "products", token);
        request.Content = JsonContent.Create(product);
        return await ReadProductAsync(request, HttpStatusCode.Created);
    }

    public async Task<ProductDto> UpdateProductAsync(Guid id, SaveProductRequest product)
    {
        using var request = ApiClient.CreateAuthorizedRequest(HttpMethod.Put, $"products/{id}", token);
        request.Content = JsonContent.Create(product);
        return await ReadProductAsync(request, HttpStatusCode.OK, id);
    }

    public async Task DeleteProductAsync(Guid id)
    {
        using var request = ApiClient.CreateAuthorizedRequest(HttpMethod.Delete, $"products/{id}", token);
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

    private async Task<T> SendAsync<T>(HttpRequestMessage request, HttpStatusCode successStatus) where T : class
    {
        sessionClosed.ThrowIfCancellationRequested();
        AccessMessageChanged?.Invoke(string.Empty);
        try
        {
            var result = await _api.SendAsync<T>(request, successStatus, sessionClosed);
            sessionClosed.ThrowIfCancellationRequested();
            return result;
        }
        catch (ApiException exception)
        {
            sessionClosed.ThrowIfCancellationRequested();
            if (exception.StatusCode == HttpStatusCode.Unauthorized)
                SessionEnded?.Invoke(exception.Message);
            else if (exception.StatusCode == HttpStatusCode.Forbidden)
                await RefreshAccessAsync(exception);

            throw;
        }
    }

    private async Task RefreshAccessAsync(ApiException denial)
    {
        AccessMessageChanged?.Invoke(denial.Message);
        try
        {
            var session = await authApi.GetCurrentSessionAsync(token, sessionClosed);
            sessionClosed.ThrowIfCancellationRequested();
            RoleRefreshed?.Invoke(session.Role);
        }
        catch (ApiException exception)
        {
            sessionClosed.ThrowIfCancellationRequested();
            if (exception.StatusCode == HttpStatusCode.Unauthorized)
                SessionEnded?.Invoke(exception.Message);
            else
            {
                AccessMessageChanged?.Invoke($"{denial.Message} {exception.Message}");
                if (denial.CurrentRole is AccountRole.Administrator or AccountRole.Manager or AccountRole.Chef)
                    RoleRefreshed?.Invoke(denial.CurrentRole);
            }
        }
    }

    private static bool IsValidProduct(ProductDto? product) =>
        product is not null && product.Id != Guid.Empty && !string.IsNullOrWhiteSpace(product.Name);

    private static bool IsValidDish(DishDto? dish) =>
        dish is not null && dish.Id != Guid.Empty && !string.IsNullOrWhiteSpace(dish.Name);

    private static bool AreValidTags(DishTagDto[]? tags) =>
        tags is not null && tags.All(tag =>
            tag is not null && tag.Id != Guid.Empty && !string.IsNullOrWhiteSpace(tag.Name));
}
