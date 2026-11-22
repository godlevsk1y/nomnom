using CatalogService.Contracts.Dishes;
using CatalogService.Domain.Models;
using CSharpFunctionalExtensions;
using FluentValidation;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Extensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Dishes.Commands.CreateDish;

public sealed class CreateDishHandler(IDishesRepository dishes, IValidator<CreateDishCommand> validator, TimeProvider clock)
    : ICommandHandler<CreateDishCommand, DishDto>
{
    public async Task<Result<DishDto, Error>> Handle(CreateDishCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var input = DishInput.FromValidated(command.Request);
        var dish = Dish.Create(input.Name, input.CategoryId, input.BaseId, input.Yield,
            command.AccountId, clock.GetUtcNow().UtcDateTime, input.PhotoId);
        var ingredients = DishInput.CreateIngredients(dish.Id, command.Request);
        if (ingredients.IsFailure)
        {
            return ingredients.Error;
        }

        var saved = await dishes.AddAsync(dish, ingredients.Value, cancellationToken);
        return saved.IsFailure ? saved.Error : DishInput.ToDto(dish);
    }
}
