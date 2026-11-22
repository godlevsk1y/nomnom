using CatalogService.Contracts.Products;
using CatalogService.Core.Features.Products.Commands.CreateProduct;
using CatalogService.Core.Features.Products.Commands.DeleteProduct;
using CatalogService.Core.Features.Products.Commands.UpdateProduct;
using CatalogService.Core.Features.Products.Queries.GetProductDetails;
using CatalogService.Core.Features.Products.Queries.ListProducts;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace CatalogService.Web.Endpoints;

internal static class ProductsEndpoints
{
    internal static void MapProductsEndpoints(this WebApplication app)
    {
        var products = app.MapGroup("/products").RequireAuthorization()
            .AddEndpointFilter(async (invocation, next) =>
            {
                invocation.HttpContext.Response.Headers.CacheControl = "no-store";
                return await next(invocation);
            });
        products.MapGet("", ListProductsAsync);
        products.MapGet("/{productId:guid}", GetProductDetailsAsync);

        var writes = products.MapGroup("").RequireAuthorization(policy => policy.RequireRole("Administrator", "Manager"));
        writes.MapPost("", CreateProductAsync);
        writes.MapPut("/{productId:guid}", UpdateProductAsync);
        writes.MapDelete("/{productId:guid}", DeleteProductAsync);
    }

    private static async Task<IResult> CreateProductAsync(
        SaveProductRequest request, ICommandHandler<CreateProductCommand, ProductDto> handler,
        CancellationToken cancellationToken)
    {
        var command = new CreateProductCommand(request);
        var result = await handler.Handle(command, cancellationToken);
        return result.IsFailure
            ? EndpointResults.Error(result.Error)
            : EndpointResults.Created($"/products/{result.Value.Id}", result.Value);
    }

    private static async Task<IResult> UpdateProductAsync(
        Guid productId, SaveProductRequest request, ICommandHandler<UpdateProductCommand, ProductDto> handler,
        CancellationToken cancellationToken)
    {
        var command = new UpdateProductCommand(productId, request);
        var result = await handler.Handle(command, cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> DeleteProductAsync(
        Guid productId, ICommandHandler<DeleteProductCommand, DeleteProductResponse> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new DeleteProductCommand(productId), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> ListProductsAsync(
        string? search, IQueryHandler<ListProductsQuery, Result<ProductDto[], Error>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new ListProductsQuery(search), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> GetProductDetailsAsync(
        Guid productId, IQueryHandler<GetProductDetailsQuery, Result<ProductDto, Error>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new GetProductDetailsQuery(productId), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }
}
