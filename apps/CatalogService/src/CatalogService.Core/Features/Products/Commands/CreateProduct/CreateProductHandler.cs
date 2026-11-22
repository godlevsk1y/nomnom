using CatalogService.Contracts.Products;
using CatalogService.Domain.Models;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Products.Commands.CreateProduct;

public sealed class CreateProductHandler(IProductsRepository products, TimeProvider clock)
    : ICommandHandler<CreateProductCommand, ProductDto>
{
    public async Task<Result<ProductDto, Error>> Handle(
        CreateProductCommand command, CancellationToken cancellationToken)
    {
        var input = ProductInput.Validate(command.Request);
        if (input.IsFailure)
        {
            return input.Error;
        }

        var product = Product.Create(input.Value.Name, input.Value.Nutrients, command.AccountId,
            clock.GetUtcNow().UtcDateTime);
        var saved = await products.AddAsync(product, cancellationToken);
        return saved.IsFailure ? saved.Error : product.ToDto();
    }
}
