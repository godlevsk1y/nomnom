using CatalogService.Domain.ValueObjects;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.Models;

public sealed class Product
{
    public ProductId Id { get; private set; } = null!;
    public ProductName Name { get; private set; } = null!;
    public ProductNutrients Nutrients { get; private set; } = null!;
    public CatalogRecordState State { get; private set; } = null!;

    private Product() { }

    public static Result<Product, Error> Create(
        ProductName name, ProductNutrients nutrients, Guid authorId, DateTimeOffset createdAt) =>
        CatalogRecordState.Create(authorId, createdAt).Map(state => new Product
        {
            Id = ProductId.New(),
            Name = name,
            Nutrients = nutrients,
            State = state,
        });

    public UnitResult<Error> Edit(ProductName name, ProductNutrients nutrients, Guid editorId, DateTimeOffset modifiedAt)
    {
        var state = State.Edit(editorId, modifiedAt);
        if (state.IsFailure)
        {
            return state.Error;
        }

        Name = name;
        Nutrients = nutrients;
        State = state.Value;
        return UnitResult.Success<Error>();
    }

    public void MarkDeleted(DateTimeOffset deletedAt) => State = State.MarkDeleted(deletedAt);

    public void ClearAccountReferences(Guid accountId) => State = State.ClearAccountReferences(accountId);
}
