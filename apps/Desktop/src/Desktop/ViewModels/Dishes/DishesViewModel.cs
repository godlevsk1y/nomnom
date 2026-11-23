using CatalogService.Contracts.Dishes;
using Desktop.Services.Catalog;
using Desktop.Services.Http;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Dishes;

internal sealed class DishesViewModel(CatalogApiClient api, CancellationToken windowClosed) : OperationViewModel
{
    private bool _loadStarted;
    private bool _searchPending;
    private DishDto? _selectedDish;

    public string Search { get; set; } = string.Empty;

    public IReadOnlyList<DishCategoryViewModel> Categories
    {
        get;
        private set => Change(ref field, value);
    } = [];

    public IReadOnlyList<DishDto> Dishes
    {
        get;
        private set => Change(ref field, value);
    } = [];

    public DishDetailsDto? Details
    {
        get;
        private set => Change(ref field, value);
    }

    public string EmptyMessage
    {
        get;
        private set => Change(ref field, value);
    } = string.Empty;

    public bool CanRetry
    {
        get;
        private set => Change(ref field, value);
    }

    public bool IsDetailsOpen => _selectedDish is not null;

    public Task LoadAsync()
    {
        if (_loadStarted)
            return Task.CompletedTask;

        _loadStarted = true;
        return SearchAsync();
    }

    public Task SearchAsync()
    {
        if (!_loadStarted || IsDetailsOpen || windowClosed.IsCancellationRequested)
            return Task.CompletedTask;

        _searchPending = true;
        return RunAsync<bool>(async () =>
        {
            do
            {
                _searchPending = false;
                EmptyMessage = string.Empty;
                if (!await ReadAsync(ReadDishesAsync) && !_searchPending && !windowClosed.IsCancellationRequested)
                    Dishes = [];
            } while (_searchPending && !windowClosed.IsCancellationRequested);

            return true;
        });
    }

    public Task SelectAsync(DishDto dish) => RunAsync<bool>(async () =>
    {
        Change(ref _selectedDish, dish, nameof(IsDetailsOpen));
        return await ReadAsync(async () => Details = await api.GetDishAsync(dish.Id));
    });

    public Task RetryAsync() => _selectedDish is { } dish ? SelectAsync(dish) : SearchAsync();

    public void Back()
    {
        Details = null;
        Message = string.Empty;
        CanRetry = false;
        Change(ref _selectedDish, null, nameof(IsDetailsOpen));
    }

    private async Task ReadDishesAsync()
    {
        if (Categories.Count == 0)
        {
            var categories = await api.ListDishCategoriesAsync();
            Categories = categories.Select(tag => new DishCategoryViewModel(tag)).ToArray();
        }

        _searchPending = false;
        var search = Search.Trim();
        var categoryIds = Categories.Where(category => category.IsSelected).Select(category => category.Id).ToArray();
        var dishes = await api.ListDishesAsync(search, categoryIds);
        if (_searchPending)
            return;

        var emptyMessage = string.Empty;
        if (dishes.Length == 0)
        {
            var catalogIsEmpty = (search.Length == 0 && categoryIds.Length == 0) ||
                (await api.ListDishesAsync(string.Empty, [])).Length == 0;
            emptyMessage = catalogIsEmpty ? "Каталог блюд пуст." : "Блюда не найдены.";
        }

        if (!_searchPending)
        {
            Dishes = dishes;
            EmptyMessage = emptyMessage;
        }
    }

    private async Task<bool> ReadAsync(Func<Task> read)
    {
        CanRetry = false;
        Message = string.Empty;
        try
        {
            await read();
            return true;
        }
        catch (ApiException exception) when (!windowClosed.IsCancellationRequested)
        {
            if (!_searchPending)
            {
                Message = exception.Message;
                CanRetry = true;
            }

            return false;
        }
        catch (OperationCanceledException) when (windowClosed.IsCancellationRequested)
        {
            return false;
        }
    }
}

internal sealed class DishCategoryViewModel(DishTagDto tag)
{
    public Guid Id => tag.Id;
    public string Name => tag.Name;
    public bool IsSelected { get; set; }
}
