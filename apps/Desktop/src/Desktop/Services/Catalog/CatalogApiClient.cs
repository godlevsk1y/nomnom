using System.Net;
using System.Net.Http;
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
        var product = await SendAsync<ProductDto>(request, HttpStatusCode.OK);
        if (!IsValidProduct(product) || product.Id != id)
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
}
