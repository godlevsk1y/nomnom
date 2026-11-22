using CatalogService.Contracts.Products;
using CatalogService.Domain.Ids;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Products.Commands.DeleteProduct;

public sealed class DeleteProductHandler(IProductsRepository products, TimeProvider clock)
    : ICommandHandler<DeleteProductCommand, DeleteProductResponse>
{
    public async Task<Result<DeleteProductResponse, Error>> Handle(
        DeleteProductCommand command, CancellationToken cancellationToken)
    {
        var id = ProductId.Create(command.ProductId);
        if (id.IsFailure)
        {
            return ProductErrors.NotFound();
        }

        return await products.ChangeActiveAsync<DeleteProductResponse>(id.Value, async (product, token) =>
        {
            var hasIngredients = await products.HasIngredientsAsync(product.Id, token);
            return product.TrySoftDelete(hasIngredients, clock.GetUtcNow().UtcDateTime)
                ? new DeleteProductResponse(command.ProductId, true)
                : ProductErrors.InUse();
        }, cancellationToken);
    }
}
