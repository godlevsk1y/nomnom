using System.Collections.ObjectModel;
using System.Net;
using CatalogService.Contracts.Dishes;
using CatalogService.Contracts.Products;
using Desktop.Models.Dishes;
using Desktop.Services.Catalog;
using Desktop.Services.Files;
using Desktop.Services.Http;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Dishes;

internal sealed class DishEditorViewModel(
    CatalogApiClient api, FileApiClient files, CancellationToken windowClosed, DishDetailsDto? dish) : OperationViewModel
{
    public string Title => dish is null ? "Создание блюда" : "Редактирование блюда";
    public string SaveLabel => dish is null ? "Создать" : "Сохранить";
    public bool IsNew => dish is null;
    public DishPhoto? Photo { get; set; }
    public string Name { get; set; } = dish?.Name ?? string.Empty;
    public string Yield { get; set; } = AmountInput.Format(dish?.YieldGrams);

    public DishTagDto? Category
    {
        get;
        set => Change(ref field, value);
    }

    public DishTagDto? Base
    {
        get;
        set => Change(ref field, value);
    }

    public ProductDto? Product
    {
        get;
        set => Change(ref field, value);
    }

    public string Weight
    {
        get;
        set => Change(ref field, value);
    } = string.Empty;

    public IReadOnlyList<DishTagDto> Categories
    {
        get;
        private set => Change(ref field, value);
    } = [];

    public IReadOnlyList<DishTagDto> Bases
    {
        get;
        private set => Change(ref field, value);
    } = [];

    public IReadOnlyList<ProductDto> Products
    {
        get;
        private set => Change(ref field, value);
    } = [];

    public ObservableCollection<IngredientDto> Ingredients { get; } = dish is null ? [] : new(dish.Ingredients);

    public bool CanLoad
    {
        get;
        private set => Change(ref field, value);
    } = true;

    public bool CanSave
    {
        get;
        private set => Change(ref field, value);
    }

    public bool CanCopy
    {
        get;
        private set => Change(ref field, value);
    }

    public Task LoadAsync()
    {
        if (!CanLoad)
            return Task.CompletedTask;

        return RunRequestAsync<bool>(async () =>
        {
            var tags = await api.ListDishTagsAsync();
            var products = await api.ListProductsAsync(string.Empty);
            if (!CanLoad)
                return false;

            Categories = tags.Categories;
            Bases = tags.Bases;
            if (dish is not null)
            {
                Category = Categories.FirstOrDefault(category => category.Id == dish.CategoryId);
                Base = Bases.FirstOrDefault(baseTag => baseTag.Id == dish.BaseId);
            }

            Products = products;
            CanLoad = false;
            CanSave = true;
            if (dish is null && products.Length == 0)
                Message = "Каталог продуктов пуст. Добавьте продукт перед созданием блюда.";

            return true;
        });
    }

    public void AddIngredient()
    {
        if (Product is not { } product)
            Message = "Выберите продукт.";
        else if (Ingredients.Any(ingredient => ingredient.ProductId == product.Id))
            Message = "Этот продукт уже есть в составе.";
        else if (!AmountInput.TryParse(Weight, out var weight) || weight <= 0)
            Message = "Укажите вес больше нуля с точностью до сотых грамма.";
        else
        {
            Ingredients.Add(new IngredientDto(product.Id, product.Name, weight));
            Product = null;
            Weight = string.Empty;
            Message = string.Empty;
        }
    }

    public void RemoveIngredient(IngredientDto ingredient)
    {
        Ingredients.Remove(ingredient);
        if (CanSave)
            Message = string.Empty;
    }

    public void RevokeAccess()
    {
        CanLoad = false;
        CanSave = false;
        CanCopy = true;
        Message = "Недостаточно прав для сохранения блюда. Данные доступны для копирования.";
    }

    public Task<DishSaveResult?> SaveAsync()
    {
        if (!CanSave)
            return Task.FromResult<DishSaveResult?>(null);

        return RunRequestAsync<DishSaveResult>(async () =>
        {
            if (GetRequest() is not { } request)
                return null;

            string? uploadError = null;
            if (IsNew && Photo is { } photo)
            {
                try
                {
                    request = request with { PhotoId = await files.UploadPhotoAsync(photo.Content) };
                }
                catch (ApiException exception) when (
                    exception.StatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden))
                {
                    uploadError = exception.Message;
                }
            }

            if (!CanSave)
                return null;

            try
            {
                var saved = dish is null
                    ? await api.CreateDishAsync(request)
                    : await api.UpdateDishAsync(dish.Id, request);
                var message = IsNew ? "Блюдо создано." : "Изменения сохранены.";
                if (uploadError is not null)
                    message = $"Блюдо сохранено без фотографии. {uploadError}";

                return new DishSaveResult(saved, message);
            }
            catch (ApiException exception) when (exception.OutcomeUnconfirmed)
            {
                Message = "Сохранение блюда не подтверждено. Проверьте список перед повторной попыткой.";
                return null;
            }
        });
    }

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
            catch (OperationCanceledException) when (windowClosed.IsCancellationRequested)
            {
                return default;
            }
            catch (ApiException exception) when (exception.StatusCode == HttpStatusCode.Forbidden && CanCopy)
            {
                return default;
            }
        });
    }

    private SaveDishRequest? GetRequest()
    {
        if (string.IsNullOrWhiteSpace(Name))
            Message = "Укажите название блюда.";
        else if (Category is not { } category)
            Message = "Выберите категорию.";
        else if (Base is not { } baseTag)
            Message = "Выберите основу.";
        else if (!AmountInput.TryParse(Yield, out var yield) || yield <= 0)
            Message = "Укажите выход больше нуля с точностью до сотых грамма.";
        else if (Ingredients.Count == 0)
            Message = "Добавьте хотя бы один ингредиент.";
        else
            return new SaveDishRequest(Name, category.Id, baseTag.Id, yield, null,
                Ingredients.Select(ingredient => new SaveIngredientRequest(ingredient.ProductId, ingredient.WeightGrams)).ToArray());

        return null;
    }
}

internal sealed record DishSaveResult(DishDto Dish, string Message);
