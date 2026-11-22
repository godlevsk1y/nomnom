using CatalogService.Contracts.Products;
using CatalogService.Domain.Ids;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Products.Commands.UpdateProduct;

public sealed class UpdateProductHandler(IProductsRepository products, TimeProvider clock)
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

        var input = ProductInput.Validate(command.Request);
        if (input.IsFailure)
        {
            return input.Error;
        }

        return await products.ChangeActiveAsync<ProductDto>(id.Value, (product, _) =>
        {
            product.Edit(input.Value.Name, input.Value.Nutrients, command.AccountId, clock.GetUtcNow().UtcDateTime);
            return Task.FromResult<Result<ProductDto, Error>>(product.ToDto());
        }, cancellationToken);
    }
}
