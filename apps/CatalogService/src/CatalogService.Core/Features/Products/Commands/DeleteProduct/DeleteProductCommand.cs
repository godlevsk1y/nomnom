using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Products.Commands.DeleteProduct;

public sealed record DeleteProductCommand(Guid ProductId) : ICommand;
