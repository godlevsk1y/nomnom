using CatalogService.Contracts.Products;
using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Products.Commands.UpdateProduct;

public sealed record UpdateProductCommand(Guid ProductId, SaveProductRequest Request, Guid AccountId) : ICommand;
