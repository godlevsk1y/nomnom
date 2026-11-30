using CatalogService.Contracts.Dishes;
using CatalogService.Domain.Ids;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Dishes.Commands.DeleteDish;

public sealed class DeleteDishHandler(IDishesRepository dishes)
    : ICommandHandler<DeleteDishCommand, DeleteDishResponse>
{
    public async Task<Result<DeleteDishResponse, Error>> Handle(
        DeleteDishCommand command, CancellationToken cancellationToken)
    {
        var id = DishId.Create(command.DishId);
        if (id.IsFailure)
        {
            return DishErrors.NotFound();
        }

        var deleted = await dishes.DeleteActiveAsync(id.Value, cancellationToken);
        return deleted.IsFailure ? deleted.Error : new DeleteDishResponse(command.DishId, true);
    }
}
