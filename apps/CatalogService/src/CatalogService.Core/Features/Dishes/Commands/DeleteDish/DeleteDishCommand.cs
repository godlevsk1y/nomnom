using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Dishes.Commands.DeleteDish;

public sealed record DeleteDishCommand(Guid DishId) : ICommand;
