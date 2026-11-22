using CatalogService.Contracts.Products;
using CatalogService.Domain.Models;
using CatalogService.Domain.ValueObjects;
using CSharpFunctionalExtensions;
using FluentValidation;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Extensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Products.Commands.CreateProduct;

public sealed class CreateProductHandler(IProductsRepository products, IValidator<CreateProductCommand> validator)
    : ICommandHandler<CreateProductCommand, ProductDto>
{
    public async Task<Result<ProductDto, Error>> Handle(
        CreateProductCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
        {
            return validationResult.ToError();
        }

        var request = command.Request;
        var name = ProductName.Create(request.Name).Value;
        var nutrients = ProductNutrients.Create(
            request.Protein!.Value, request.Fat!.Value, request.Carbohydrates!.Value).Value;

        var product = Product.Create(name, nutrients);
        var saved = await products.AddAsync(product, cancellationToken);
        return saved.IsFailure
            ? saved.Error
            : new ProductDto(product.Id.Value, name.Value, nutrients.Protein, nutrients.Fat, nutrients.Carbohydrates);
    }
}
