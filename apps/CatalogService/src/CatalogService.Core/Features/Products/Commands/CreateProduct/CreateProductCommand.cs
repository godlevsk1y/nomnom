using CatalogService.Contracts.Products;
using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Products.Commands.CreateProduct;

public sealed record CreateProductCommand(SaveProductRequest Request, Guid AccountId) : ICommand;
