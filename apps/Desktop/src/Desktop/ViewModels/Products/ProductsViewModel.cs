using System.Net;
using CatalogService.Contracts.Products;
using Desktop.Services.Catalog;
using Desktop.Services.Http;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Products;

internal sealed class ProductsViewModel(CatalogApiClient api, CancellationToken windowClosed) : OperationViewModel
{
    private const string SaveUnconfirmed = "Сохранение продукта не подтверждено. Проверьте список перед повторной попыткой.";

    private bool _loadStarted;
    private string _appliedSearch = string.Empty;
    private Func<Task>? _failedRequest;

    public string Search { get; set; } = string.Empty;

    public IReadOnlyList<ProductDto> Products
    {
        get;
        private set => Change(ref field, value);
    } = [];

    public ProductDto? SelectedRow
    {
        get;
        private set => Change(ref field, value);
    }

    public ProductDto? SelectedProduct
    {
        get;
        private set => Change(ref field, value);
    }

    public ProductFieldsViewModel? Editor
    {
        get;
        private set => Change(ref field, value);
    }

    public string EmptyMessage
    {
        get;
        private set => Change(ref field, value);
    } = string.Empty;

    public bool CanManage
    {
        get;
        private set => Change(ref field, value);
    } = true;

    public bool CanRetry => _failedRequest is not null;

    public Task LoadAsync() => _loadStarted ? Task.CompletedTask : SearchAsync();

    public Task SearchAsync()
    {
        var search = Search.Trim();
        return RunReadAsync(async () =>
        {
            _loadStarted = true;
            await ReadProductsAsync(search);
            _appliedSearch = search;
        });
    }

    public Task SelectAsync(ProductDto row) => RunReadAsync(async () =>
    {
        var previousRow = SelectedRow;
        SelectedRow = row;
        try
        {
            var product = await api.GetProductAsync(row.Id);
            if (CanManage)
                ShowProduct(product);
        }
        catch (ApiException) when (CanManage && !windowClosed.IsCancellationRequested)
        {
            SelectedRow = previousRow;
            throw;
        }
    });

    public Task RetryAsync() => _failedRequest?.Invoke() ?? Task.CompletedTask;

    public void ClearMessage() => Message = string.Empty;

    public Task<ProductDto?> CreateAsync(ProductFieldsViewModel fields) =>
        RunRequestAsync(async () => GetRequest(fields) is { } request
            ? await api.CreateProductAsync(request)
            : null, SaveUnconfirmed);

    public Task RefreshAfterCreationAsync(ProductDto product) =>
        RunReadAsync(() => ReadProductsAsync(_appliedSearch, product), "Продукт создан.");

    public Task SaveAsync()
    {
        if (SelectedProduct is not { } product || Editor is not { } editor)
            return Task.CompletedTask;

        return RunRequestAsync<bool>(async () =>
        {
            if (GetRequest(editor) is not { } request)
                return false;

            var updated = await api.UpdateProductAsync(product.Id, request);
            if (!CanManage)
                return true;

            ShowProduct(updated);
            await ReadAsync(() => ReadProductsAsync(_appliedSearch, updated), "Изменения сохранены.");
            return true;
        }, SaveUnconfirmed);
    }

    public Task DeleteAsync(ProductDto product) => RunRequestAsync<bool>(async () =>
    {
        await api.DeleteProductAsync(product.Id);
        ShowProduct(null);
        SelectedRow = null;
        Products = Products.Where(row => row.Id != product.Id).ToArray();
        await ReadAsync(() => ReadProductsAsync(_appliedSearch), "Продукт удалён.");
        return true;
    }, "Удаление продукта не подтверждено. Проверьте список перед повторной попыткой.");

    public void RevokeAccess()
    {
        CanManage = false;
        SelectedRow = null;
        Products = [];
        EmptyMessage = string.Empty;
        Change(ref _failedRequest, null, nameof(CanRetry));
    }

    private void ShowProduct(ProductDto? product)
    {
        SelectedProduct = product;
        Editor = product is null ? null : new ProductFieldsViewModel(product);
    }

    private SaveProductRequest? GetRequest(ProductFieldsViewModel fields)
    {
        var request = fields.ToRequest();
        if (request is null)
            Message = "Укажите белки, жиры и углеводы числами с точностью до сотых грамма.";

        return request;
    }

    private async Task ReadProductsAsync(string search, ProductDto? savedProduct = null)
    {
        var products = await api.ListProductsAsync(search);
        if (!CanManage)
            return;

        var emptyMessage = string.Empty;
        if (products.Length == 0)
        {
            var catalogIsEmpty = search.Length == 0 || (await api.ListProductsAsync(string.Empty)).Length == 0;
            emptyMessage = catalogIsEmpty ? "Каталог продуктов пуст." : "Продукты не найдены.";
        }

        if (!CanManage)
            return;

        Products = products;
        EmptyMessage = emptyMessage;
        SelectedRow = products.FirstOrDefault(row => row.Id == savedProduct?.Id);
        var product = SelectedRow is null ? null : savedProduct;
        if (product != SelectedProduct)
            ShowProduct(product);
    }

    private Task RunReadAsync(Func<Task> request, string? successMessage = null) => RunRequestAsync<bool>(async () =>
    {
        await ReadAsync(request, successMessage);
        return true;
    });

    private async Task ReadAsync(Func<Task> request, string? successMessage)
    {
        try
        {
            await request();
            Message = successMessage ?? string.Empty;
        }
        catch (ApiException exception) when (!windowClosed.IsCancellationRequested)
        {
            if (CanManage && exception.StatusCode != HttpStatusCode.Forbidden)
                Change(ref _failedRequest, () => RunReadAsync(request, successMessage), nameof(CanRetry));

            if (exception.StatusCode == HttpStatusCode.Forbidden && successMessage is null)
                return;

            Message = successMessage is null
                ? exception.Message
                : $"{successMessage} Не удалось обновить список. {exception.Message}";
        }
    }

    private Task<T?> RunRequestAsync<T>(Func<Task<T?>> request, string? unconfirmedMessage = null)
    {
        if (!CanManage || windowClosed.IsCancellationRequested)
            return Task.FromResult<T?>(default);

        return RunAsync<T>(async () =>
        {
            Change(ref _failedRequest, null, nameof(CanRetry));
            try
            {
                return await request();
            }
            catch (Exception exception) when (
                windowClosed.IsCancellationRequested && exception is OperationCanceledException or ApiException)
            {
                return default;
            }
            catch (ApiException exception) when (unconfirmedMessage is not null && exception.OutcomeUnconfirmed)
            {
                Message = unconfirmedMessage;
                return default;
            }
        });
    }
}
