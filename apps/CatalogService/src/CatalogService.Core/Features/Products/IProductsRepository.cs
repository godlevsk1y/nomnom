using CatalogService.Domain.Ids;
using CatalogService.Domain.Models;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Products;

public interface IProductsRepository
{
    Task<UnitResult<Error>> AddAsync(Product product, CancellationToken cancellationToken);

    Task<Result<T, Error>> ChangeActiveAsync<T>(ProductId id,
        Func<Product, CancellationToken, Task<Result<T, Error>>> change, CancellationToken cancellationToken);

    Task<bool> HasIngredientsAsync(ProductId id, CancellationToken cancellationToken);
}
