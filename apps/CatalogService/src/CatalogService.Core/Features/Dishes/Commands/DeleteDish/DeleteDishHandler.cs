using CatalogService.Contracts.Dishes;
using CatalogService.Domain.Ids;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Dishes.Commands.DeleteDish;

public sealed class DeleteDishHandler(IDishesRepository dishes, TimeProvider clock)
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

        return await dishes.ChangeActiveAsync<DeleteDishResponse>(id.Value, (dish, _) =>
        {
            dish.SoftDelete(clock.GetUtcNow().UtcDateTime);
            return Task.FromResult<Result<DeleteDishResponse, Error>>(new DeleteDishResponse(command.DishId, true));
        }, cancellationToken);
    }
}
