using CatalogService.Domain.ValueObjects;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.Models;

public sealed class Recipe
{
    public Guid Id { get; private set; }
    public CatalogName Name { get; private set; } = null!;
    public PreparationText PreparationText { get; private set; } = null!;
    public DishId DishId { get; private set; } = null!;
    public CatalogRecordState State { get; private set; } = null!;

    private Recipe() { }

    public static Result<Recipe, Error> Create(
        CatalogName name, PreparationText preparationText, DishId dishId, Guid authorId, DateTimeOffset createdAt) =>
        CatalogRecordState.Create(authorId, createdAt).Map(state => new Recipe
        {
            Id = Guid.NewGuid(),
            Name = name,
            PreparationText = preparationText,
            DishId = dishId,
            State = state,
        });

    public UnitResult<Error> Edit(
        CatalogName name, PreparationText preparationText, Guid editorId, DateTimeOffset modifiedAt)
    {
        var state = State.Edit(editorId, modifiedAt);
        if (state.IsFailure)
        {
            return state.Error;
        }

        Name = name;
        PreparationText = preparationText;
        State = state.Value;
        return UnitResult.Success<Error>();
    }

    public void MarkDeleted(DateTimeOffset deletedAt) => State = State.MarkDeleted(deletedAt);

    public void ClearAccountReferences(Guid accountId) => State = State.ClearAccountReferences(accountId);
}
