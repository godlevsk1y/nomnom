using CatalogService.Contracts.Dishes;
using CatalogService.Domain.Ids;
using CSharpFunctionalExtensions;
using FluentValidation;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Extensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Dishes.Commands.UpdateDish;

public sealed class UpdateDishHandler(IDishesRepository dishes, IValidator<UpdateDishCommand> validator, TimeProvider clock)
    : ICommandHandler<UpdateDishCommand, DishDto>
{
    public async Task<Result<DishDto, Error>> Handle(UpdateDishCommand command, CancellationToken cancellationToken)
    {
        var id = DishId.Create(command.DishId);
        if (id.IsFailure)
        {
            return DishErrors.NotFound();
        }

        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var input = DishInput.FromValidated(command.Request);
        var ingredients = DishInput.CreateIngredients(id.Value, command.Request);
        if (ingredients.IsFailure)
        {
            return ingredients.Error;
        }

        var saved = await dishes.UpdateActiveAsync(ingredients.Value, dish =>
            dish.Edit(input.Name, input.CategoryId, input.BaseId, input.Yield,
                command.AccountId, clock.GetUtcNow().UtcDateTime,
                command.Request.RemovePhoto ? null : input.PhotoId ?? dish.PhotoId), cancellationToken);
        return saved.IsFailure ? saved.Error : DishInput.ToDto(saved.Value);
    }
}
