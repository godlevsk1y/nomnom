using System.Security.Claims;
using CatalogService.Contracts.Dishes;
using CatalogService.Core.Features.Dishes.Commands.CreateDish;
using CatalogService.Core.Features.Dishes.Commands.DeleteDish;
using CatalogService.Core.Features.Dishes.Commands.UpdateDish;
using CatalogService.Core.Features.Dishes.Queries.GetDishDetails;
using CatalogService.Core.Features.Dishes.Queries.ListDishes;
using CatalogService.Core.Features.Dishes.Queries.ListDishTags;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace CatalogService.Web.Endpoints;

internal static class DishesEndpoints
{
    internal static void MapDishesEndpoints(this WebApplication app)
    {
        var dishes = app.MapGroup("/dishes").RequireAuthorization();
        dishes.MapGet("", ListDishesAsync);
        dishes.MapGet("/{dishId:guid}", GetDishDetailsAsync);
        dishes.MapGet("/tags", ListDishTagsAsync);

        var writes = dishes.MapGroup("").RequireAuthorization(policy => policy.RequireRole("Administrator", "Manager"));
        writes.MapPost("", CreateDishAsync);
        writes.MapPut("/{dishId:guid}", UpdateDishAsync);
        writes.MapDelete("/{dishId:guid}", DeleteDishAsync);
    }

    private static async Task<IResult> CreateDishAsync(
        SaveDishRequest request, ClaimsPrincipal user, ICommandHandler<CreateDishCommand, DishDto> handler,
        CancellationToken cancellationToken)
    {
        var command = new CreateDishCommand(request, Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!));
        var result = await handler.Handle(command, cancellationToken);
        return result.IsFailure
            ? EndpointResults.Error(result.Error)
            : EndpointResults.Created($"/dishes/{result.Value.Id}", result.Value);
    }

    private static async Task<IResult> UpdateDishAsync(
        Guid dishId, SaveDishRequest request, ClaimsPrincipal user, ICommandHandler<UpdateDishCommand, DishDto> handler,
        CancellationToken cancellationToken)
    {
        var command = new UpdateDishCommand(dishId, request, Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!));
        var result = await handler.Handle(command, cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> DeleteDishAsync(
        Guid dishId, ICommandHandler<DeleteDishCommand, DeleteDishResponse> handler, CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new DeleteDishCommand(dishId), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> ListDishesAsync(
        string? search, Guid[]? categoryIds, IQueryHandler<ListDishesQuery, Result<DishDto[], Error>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new ListDishesQuery(search, categoryIds ?? []), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> GetDishDetailsAsync(
        Guid dishId, IQueryHandler<GetDishDetailsQuery, Result<DishDetailsDto, Error>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new GetDishDetailsQuery(dishId), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> ListDishTagsAsync(
        IQueryHandler<ListDishTagsQuery, Result<DishTagsDto, Error>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new ListDishTagsQuery(), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }
}
