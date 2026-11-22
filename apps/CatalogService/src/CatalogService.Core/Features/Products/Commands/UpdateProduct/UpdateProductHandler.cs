using CatalogService.Contracts.Products;
using CatalogService.Domain.Ids;
using CatalogService.Domain.ValueObjects;
using CSharpFunctionalExtensions;
using FluentValidation;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Extensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Products.Commands.UpdateProduct;

public sealed class UpdateProductHandler(IProductsRepository products, IValidator<UpdateProductCommand> validator)
    : ICommandHandler<UpdateProductCommand, ProductDto>
{
    public async Task<Result<ProductDto, Error>> Handle(
        UpdateProductCommand command, CancellationToken cancellationToken)
    {
        var id = ProductId.Create(command.ProductId);
        if (id.IsFailure)
        {
            return ProductErrors.NotFound();
        }

        var validationResult = await validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
        {
            return validationResult.ToError();
        }

        var request = command.Request;
        var name = ProductName.Create(request.Name).Value;
        var nutrients = ProductNutrients.Create(
            request.Protein!.Value, request.Fat!.Value, request.Carbohydrates!.Value).Value;

        return await products.ChangeActiveAsync<ProductDto>(id.Value, (product, _) =>
        {
            product.Edit(name, nutrients);
            return Task.FromResult<Result<ProductDto, Error>>(
                new ProductDto(product.Id.Value, name.Value, nutrients.Protein, nutrients.Fat, nutrients.Carbohydrates));
        }, cancellationToken);
    }
}
