using System.Net;
using System.Text;
using CatalogService.Contracts.Dishes;
using CatalogService.Contracts.Recipes;
using Desktop.Services.Catalog;
using Desktop.Services.Http;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Recipes;

internal sealed class RecipeEditorViewModel(
    CatalogApiClient api, CancellationToken windowClosed, RecipeDetailsDto? recipe) : OperationViewModel
{
    public string Title => IsNew ? "Создание рецепта" : "Редактирование рецепта";
    public string SaveLabel => IsNew ? "Создать" : "Сохранить";
    public bool IsNew => recipe is null;
    public string Name { get; set; } = recipe?.Name ?? string.Empty;
    public string PreparationText { get; set; } = recipe?.PreparationText ?? string.Empty;

    public IReadOnlyList<RecipeDishOption> Dishes
    {
        get;
        private set => Change(ref field, value);
    } = [];

    public RecipeDishOption? DishToInspect
    {
        get;
        set
        {
            if (field == value)
                return;

            Change(ref field, value);
            DishPreview = null;
        }
    }

    public DishDetailsDto? DishPreview
    {
        get;
        private set => Change(ref field, value);
    }

    public RecipeDishOption? SelectedDish
    {
        get;
        private set => Change(ref field, value);
    } = recipe is null ? null : new RecipeDishOption(recipe.DishId, recipe.DishName);

    public bool CanLoad
    {
        get;
        private set => Change(ref field, value);
    } = recipe is null;

    public bool CanSave
    {
        get;
        private set => Change(ref field, value);
    } = true;

    public Task LoadDishesAsync()
    {
        if (!CanLoad)
            return Task.CompletedTask;

        return RunRequestAsync<bool>(async () =>
        {
            var tags = await api.ListDishTagsAsync();
            var dishes = await api.ListDishesAsync(string.Empty, []);
            var categories = tags.Categories.ToDictionary(tag => tag.Id, tag => tag.Name);
            var bases = tags.Bases.ToDictionary(tag => tag.Id, tag => tag.Name);
            Dishes = dishes.Select(dish => new RecipeDishOption(dish.Id,
                $"{dish.Name} · {categories.GetValueOrDefault(dish.CategoryId, "Категория недоступна")} · " +
                $"{bases.GetValueOrDefault(dish.BaseId, "Основа недоступна")} · {AmountInput.Format(dish.YieldGrams)} г")).ToArray();
            CanLoad = false;
            if (Dishes.Count == 0)
                Message = "Каталог блюд пуст. Добавьте блюдо перед созданием рецепта.";

            return true;
        });
    }

    public Task PreviewDishAsync()
    {
        if (DishToInspect is not { } dish)
            return Task.CompletedTask;

        return RunRequestAsync<bool>(async () =>
        {
            DishPreview = null;
            DishPreview = await api.GetDishAsync(dish.Id);
            return true;
        });
    }

    public void ChooseDish()
    {
        if (!IsNew || !CanSave || DishToInspect is not { } dish)
            return;

        SelectedDish = dish;
        Message = string.Empty;
    }

    public void ChangeDish()
    {
        if (!IsNew || !CanSave)
            return;

        SelectedDish = null;
    }

    public void RevokeAccess()
    {
        CanLoad = false;
        CanSave = false;
        Message = "Недостаточно прав для сохранения рецепта. Текст доступен для копирования.";
    }

    public Task<RecipeDto?> SaveAsync(Func<bool> confirmEdit)
    {
        if (!CanSave || !IsReady || windowClosed.IsCancellationRequested)
            return Task.FromResult<RecipeDto?>(null);

        var name = Name.Trim();
        var text = PreparationText.Trim();
        if (SelectedDish is not { } dish)
            Message = "Выберите блюдо.";
        else if (name.Length == 0 || name.EnumerateRunes().Count() > 200 ||
            name.AsSpan().IndexOfAny("\0\r\n\v\f\u0085\u2028\u2029") >= 0)
            Message = "Укажите название длиной от 1 до 200 символов в одной строке.";
        else if (text.Length == 0 || text.Contains('\0') || text.EnumerateRunes().Count() > 20_000)
            Message = "Укажите текст приготовления длиной от 1 до 20 000 символов.";
        else if (IsNew || confirmEdit())
            return SaveRecipeAsync(name, text, dish.Id);

        return Task.FromResult<RecipeDto?>(null);
    }

    private Task<RecipeDto?> SaveRecipeAsync(string name, string text, Guid dishId) => RunRequestAsync<RecipeDto>(async () =>
    {
        await api.RefreshRoleAsync();
        if (!CanSave)
            return null;

        try
        {
            return recipe is null
                ? await api.CreateRecipeAsync(new CreateRecipeRequest(name, text, dishId))
                : await api.UpdateRecipeAsync(recipe.Id, dishId, new SaveRecipeRequest(name, text));
        }
        catch (ApiException exception) when (exception.OutcomeUnconfirmed)
        {
            Message = $"Сохранение рецепта не подтверждено. {exception.Message}";
            return null;
        }
    });

    private Task<T?> RunRequestAsync<T>(Func<Task<T?>> request)
    {
        if (windowClosed.IsCancellationRequested)
            return Task.FromResult<T?>(default);

        return RunAsync<T>(async () =>
        {
            try
            {
                return await request();
            }
            catch (Exception exception) when (
                windowClosed.IsCancellationRequested && exception is OperationCanceledException or ApiException)
            {
                return default;
            }
            catch (ApiException exception) when (exception.StatusCode == HttpStatusCode.Forbidden && !CanSave)
            {
                Message = $"{exception.Message} Текст доступен для копирования.";
                return default;
            }
        });
    }
}

internal sealed record RecipeDishOption(Guid Id, string Label);
