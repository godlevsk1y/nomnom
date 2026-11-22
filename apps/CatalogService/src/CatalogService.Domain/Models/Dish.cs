using CatalogService.Domain.ValueObjects;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.Models;

public sealed class Dish
{
    public DishId Id { get; private set; } = null!;
    public DishDetails Details { get; private set; } = null!;
    public CatalogRecordState State { get; private set; } = null!;

    private Dish() { }

    public static Result<Dish, Error> Create(DishDetails details, Guid authorId, DateTimeOffset createdAt) =>
        CatalogRecordState.Create(authorId, createdAt).Map(state => new Dish
        {
            Id = DishId.New(),
            Details = details,
            State = state,
        });

    public UnitResult<Error> Edit(DishDetails details, Guid editorId, DateTimeOffset modifiedAt)
    {
        var state = State.Edit(editorId, modifiedAt);
        if (state.IsFailure)
        {
            return state.Error;
        }

        Details = details;
        State = state.Value;
        return UnitResult.Success<Error>();
    }

    public void MarkDeleted(DateTimeOffset deletedAt) => State = State.MarkDeleted(deletedAt);

    public void ClearAccountReferences(Guid accountId) => State = State.ClearAccountReferences(accountId);
}
