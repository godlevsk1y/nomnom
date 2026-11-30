using CatalogService.Contracts.Recipes;
using CatalogService.Core.Features.Recipes.Commands.CreateRecipe;
using CatalogService.Core.Features.Recipes.Commands.DeleteRecipe;
using CatalogService.Core.Features.Recipes.Commands.UpdateRecipe;
using CatalogService.Core.Features.Recipes.Queries.GetRecipeDetails;
using CatalogService.Core.Features.Recipes.Queries.ListRecipes;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace CatalogService.Web.Endpoints;

internal static class RecipesEndpoints
{
    internal static void MapRecipesEndpoints(this WebApplication app)
    {
        var recipes = app.MapGroup("/recipes").RequireAuthorization();
        recipes.MapGet("", ListRecipesAsync);
        recipes.MapGet("/{recipeId:guid}", GetRecipeDetailsAsync);
        var writes = recipes.MapGroup("").RequireAuthorization(policy => policy.RequireRole("Administrator", "Chef"));
        writes.MapPost("", CreateRecipeAsync);
        writes.MapPut("/{recipeId:guid}", UpdateRecipeAsync);
        writes.MapDelete("/{recipeId:guid}", DeleteRecipeAsync);
    }

    private static async Task<IResult> CreateRecipeAsync(
        CreateRecipeRequest request, ICommandHandler<CreateRecipeCommand, RecipeDto> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new CreateRecipeCommand(request), cancellationToken);
        return result.IsFailure
            ? EndpointResults.Error(result.Error)
            : EndpointResults.Created($"/recipes/{result.Value.Id}", result.Value);
    }

    private static async Task<IResult> UpdateRecipeAsync(
        Guid recipeId, SaveRecipeRequest request, ICommandHandler<UpdateRecipeCommand, RecipeDto> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new UpdateRecipeCommand(recipeId, request), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> DeleteRecipeAsync(
        Guid recipeId, ICommandHandler<DeleteRecipeCommand, DeleteRecipeResponse> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new DeleteRecipeCommand(recipeId), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> ListRecipesAsync(
        string? search, IQueryHandler<ListRecipesQuery, Result<RecipeListItemDto[], Error>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new ListRecipesQuery(search), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> GetRecipeDetailsAsync(
        Guid recipeId, IQueryHandler<GetRecipeDetailsQuery, Result<RecipeDetailsDto, Error>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new GetRecipeDetailsQuery(recipeId), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }
}
