using CatalogService.Contracts.Dishes;
using Desktop.Services.Catalog;
using Desktop.Services.Files;
using Desktop.Services.Http;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Dishes;

internal sealed class DishesViewModel(
    CatalogApiClient api, FileApiClient files, CancellationToken windowClosed) : OperationViewModel
{
    private bool _loadStarted;
    private bool _searchPending;
    private DishDto? _selectedDish;
    private Guid? _savedDishId;
    private DishEditorViewModel? _editor;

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

    public bool CanManage
    {
        get;
        private set => Change(ref field, value);
    }

    public void UpdateAccess(bool canManage)
    {
        CanManage = canManage;
        if (!canManage)
            _editor?.RevokeAccess();
    }

    public DishEditorViewModel? OpenEditor(DishDetailsDto? dish)
    {
        if (!CanManage || !IsReady || windowClosed.IsCancellationRequested)
            return null;

        return _editor = new DishEditorViewModel(api, files, windowClosed, dish);
    }

    public void CloseEditor() => _editor = null;

    public async Task RefreshAfterSaveAsync(DishDto dish, bool isNew, string? photoUploadError)
    {
        _savedDishId = dish.Id;
        await SearchAsync();
        if (!windowClosed.IsCancellationRequested)
        {
            var savedMessage = isNew ? "Блюдо создано." : "Изменения сохранены.";
            if (photoUploadError is not null)
                savedMessage = $"Блюдо сохранено без фотографии. {photoUploadError}";

            Message = $"{savedMessage} {Message}".TrimEnd();
        }
    }

    public Task DeleteAsync(DishDto dish)
    {
        if (!CanManage || windowClosed.IsCancellationRequested)
            return Task.CompletedTask;

        return RunAsync<bool>(async () =>
        {
            try
            {
                await api.DeleteDishAsync(dish.Id);
            }
            catch (Exception exception) when (
                windowClosed.IsCancellationRequested && exception is OperationCanceledException or ApiException)
            {
                return false;
            }
            catch (ApiException exception) when (exception.OutcomeUnconfirmed)
            {
                Message = "Удаление блюда не подтверждено. Проверьте список перед повторной попыткой.";
                return false;
            }

            Back();
            Dishes = Dishes.Where(row => row.Id != dish.Id).ToArray();
            await RefreshDishesAsync();
            if (!windowClosed.IsCancellationRequested)
                Message = $"Блюдо удалено. {Message}".TrimEnd();

            return true;
        });
    }

    public Task LoadAsync()
    {
        if (_loadStarted)
            return Task.CompletedTask;

        _loadStarted = true;
        return SearchAsync();
    }

    public Task SearchAsync()
    {
        if (!_loadStarted || (IsDetailsOpen && _savedDishId is null) || windowClosed.IsCancellationRequested)
            return Task.CompletedTask;

        _searchPending = true;
        return RunAsync<bool>(RefreshDishesAsync);
    }

    public Task SelectAsync(DishDto dish) => RunAsync(() => ReadAsync(() => ReadDishAsync(dish)));

    public Task RetryAsync() => _selectedDish is { } dish && _savedDishId is null
        ? SelectAsync(dish)
        : SearchAsync();

    public void Back()
    {
        _savedDishId = null;
        Details = null;
        Message = string.Empty;
        CanRetry = false;
        Change(ref _selectedDish, null, nameof(IsDetailsOpen));
    }

    private async Task<bool> RefreshDishesAsync()
    {
        do
        {
            _searchPending = false;
            EmptyMessage = string.Empty;
            if (!await ReadAsync(ReadDishesAsync) && !IsDetailsOpen && !_searchPending && !windowClosed.IsCancellationRequested)
                Dishes = [];
        } while (_searchPending && !windowClosed.IsCancellationRequested);

        if (!CanRetry && !windowClosed.IsCancellationRequested && _savedDishId is { } id)
        {
            _savedDishId = null;
            if (Dishes.FirstOrDefault(dish => dish.Id == id) is { } dish)
                await ReadAsync(() => ReadDishAsync(dish));
            else if (IsDetailsOpen)
                Back();
        }

        return true;
    }

    private async Task ReadDishAsync(DishDto dish)
    {
        Change(ref _selectedDish, dish, nameof(IsDetailsOpen));
        Details = await api.GetDishAsync(dish.Id);
    }

    private async Task ReadDishesAsync()
    {
        if (Categories.Count == 0)
        {
            var tags = await api.ListDishTagsAsync();
            Categories = tags.Categories.Select(tag => new DishCategoryViewModel(tag)).ToArray();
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
