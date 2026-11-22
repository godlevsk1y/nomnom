using System.Net;
using CatalogService.Contracts.Products;
using Desktop.Services.Catalog;
using Desktop.Services.Http;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Products;

internal sealed class ProductsViewModel(CatalogApiClient api, CancellationToken windowClosed) : OperationViewModel
{
    private bool _loadStarted;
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

    public string EmptyMessage
    {
        get;
        private set => Change(ref field, value);
    } = string.Empty;

    public bool CanRetry => _failedRequest is not null;

    public Task LoadAsync() => _loadStarted ? Task.CompletedTask : SearchAsync();

    public Task SearchAsync()
    {
        var search = Search.Trim();
        return RunRequestAsync(async () =>
        {
            _loadStarted = true;
            SelectedProduct = null;
            SelectedRow = null;
            Products = [];
            EmptyMessage = string.Empty;

            var products = await api.ListProductsAsync(search);
            if (products.Length == 0)
            {
                var catalogIsEmpty = search.Length == 0 || (await api.ListProductsAsync(string.Empty)).Length == 0;
                EmptyMessage = catalogIsEmpty ? "Каталог продуктов пуст." : "Продукты не найдены.";
            }
            Products = products;
        });
    }

    public Task SelectAsync(ProductDto row) => RunRequestAsync(async () =>
    {
        SelectedRow = row;
        SelectedProduct = null;
        SelectedProduct = await api.GetProductAsync(row.Id);
    });

    public Task RetryAsync() => _failedRequest is { } request ? RunRequestAsync(request) : Task.CompletedTask;

    private Task RunRequestAsync(Func<Task> request) => RunAsync(async () =>
    {
        Change(ref _failedRequest, null, nameof(CanRetry));
        try
        {
            await request();
        }
        catch (OperationCanceledException) when (windowClosed.IsCancellationRequested)
        {
        }
        catch (ApiException exception)
        {
            if (!windowClosed.IsCancellationRequested)
            {
                Change(ref _failedRequest, request, nameof(CanRetry));
                if (exception.StatusCode != HttpStatusCode.Forbidden)
                    Message = exception.Message;
            }
        }

        return true;
    });
}
