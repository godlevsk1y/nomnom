using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.Ids;

public sealed record RecipeId
{
    public Guid Value { get; }

    private RecipeId(Guid value) => Value = value;

    internal static RecipeId New() => new(Guid.NewGuid());

    public static Result<RecipeId, Error> Create(Guid value) => value == Guid.Empty
        ? Error.Validation(new ErrorMessage("recipe.id.required", "Укажите рецепт."))
        : new RecipeId(value);
}
