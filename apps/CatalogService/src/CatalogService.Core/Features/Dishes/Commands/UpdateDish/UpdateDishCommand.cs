using CatalogService.Contracts.Dishes;
using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Dishes.Commands.UpdateDish;

public sealed record UpdateDishCommand(Guid DishId, SaveDishRequest Request, Guid AccountId) : ICommand;
