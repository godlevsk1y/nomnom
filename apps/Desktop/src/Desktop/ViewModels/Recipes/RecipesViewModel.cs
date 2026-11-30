using CatalogService.Contracts.Recipes;
using Desktop.Services.Catalog;
using Desktop.Services.Http;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Recipes;

internal sealed class RecipesViewModel(
    CatalogApiClient api, CancellationToken windowClosed) : OperationViewModel
{
    private bool _loadStarted;
    private string _appliedSearch = string.Empty;
    private Guid? _selectedRecipeId;
    private Guid? _savedRecipeId;
    private RecipeEditorViewModel? _editor;

    public string Search { get; set; } = string.Empty;

    public IReadOnlyList<RecipeListItemDto> Recipes
    {
        get;
        private set => Change(ref field, value);
    } = [];

    public RecipeDetailsDto? Details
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

    public bool IsDetailsOpen => _selectedRecipeId.HasValue;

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

    public RecipeEditorViewModel? OpenEditor(RecipeDetailsDto? recipe)
    {
        if (!CanManage || !IsReady || windowClosed.IsCancellationRequested)
            return null;

        return _editor = new RecipeEditorViewModel(api, windowClosed, recipe);
    }

    public void CloseEditor() => _editor = null;

    public Task LoadAsync()
    {
        if (_loadStarted)
            return Task.CompletedTask;

        _loadStarted = true;
        return ReadAsync(ReadListAsync);
    }

    public Task SearchAsync()
    {
        if (!IsReady)
            return Task.CompletedTask;

        _appliedSearch = Search.Trim();
        _savedRecipeId = null;
        return ReadAsync(ReadListAsync);
    }

    public Task SelectAsync(Guid id) => ReadAsync(() => ReadDetailsAsync(id));

    public Task RetryAsync() => _selectedRecipeId is { } id
        ? SelectAsync(id)
        : ReadAsync(ReadListAsync);

    public void Back()
    {
        Change(ref _selectedRecipeId, null, nameof(IsDetailsOpen));
        Details = null;
        Message = string.Empty;
        CanRetry = false;
    }

    public async Task RefreshAfterSaveAsync(Guid id)
    {
        if (windowClosed.IsCancellationRequested)
            return;

        Back();
        _savedRecipeId = id;
        await ReadAsync(ReadListAsync);
        if (!windowClosed.IsCancellationRequested)
            Message = $"Рецепт сохранён. {Message}".TrimEnd();
    }

    public Task DeleteAsync(RecipeDetailsDto recipe)
    {
        if (!CanManage || windowClosed.IsCancellationRequested)
            return Task.CompletedTask;

        return RunRequestAsync(async () =>
        {
            await api.RefreshRoleAsync();
            if (!CanManage)
            {
                Message = "Недостаточно прав для удаления рецепта.";
                return false;
            }

            try
            {
                await api.DeleteRecipeAsync(recipe.Id);
            }
            catch (ApiException exception) when (exception.OutcomeUnconfirmed)
            {
                Message = $"Удаление рецепта не подтверждено. {exception.Message}";
                return false;
            }

            Back();
            await ReadWithRetryAsync(ReadListAsync);
            if (!windowClosed.IsCancellationRequested)
                Message = $"Рецепт удалён. {Message}".TrimEnd();

            return true;
        });
    }

    private async Task ReadListAsync()
    {
        EmptyMessage = string.Empty;
        Recipes = [];
        Recipes = await api.ListRecipesAsync(_appliedSearch);
        if (Recipes.Count == 0)
            EmptyMessage = _appliedSearch.Length == 0 ? "Каталог рецептов пуст." : "Рецепты не найдены.";

        var savedId = _savedRecipeId;
        _savedRecipeId = null;
        if (savedId is { } id && Recipes.Any(recipe => recipe.Id == id))
            await ReadDetailsAsync(id);
    }

    private async Task ReadDetailsAsync(Guid id)
    {
        Change(ref _selectedRecipeId, id, nameof(IsDetailsOpen));
        Details = await api.GetRecipeAsync(id);
    }

    private Task ReadAsync(Func<Task> read) => RunRequestAsync(() => ReadWithRetryAsync(read));

    private async Task<bool> ReadWithRetryAsync(Func<Task> read)
    {
        CanRetry = false;
        try
        {
            await read();
            return true;
        }
        catch (ApiException exception) when (!windowClosed.IsCancellationRequested)
        {
            Message = exception.Message;
            CanRetry = true;
            return false;
        }
    }

    private Task RunRequestAsync(Func<Task<bool>> request)
    {
        if (windowClosed.IsCancellationRequested)
            return Task.CompletedTask;

        return RunAsync<bool>(async () =>
        {
            try
            {
                return await request();
            }
            catch (Exception exception) when (
                windowClosed.IsCancellationRequested && exception is OperationCanceledException or ApiException)
            {
                return false;
            }
        });
    }
}
