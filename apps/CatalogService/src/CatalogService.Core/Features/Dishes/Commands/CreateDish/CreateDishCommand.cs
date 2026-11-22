using CatalogService.Contracts.Dishes;
using Godleback.Shared.Core.Abstractions;

namespace CatalogService.Core.Features.Dishes.Commands.CreateDish;

public sealed record CreateDishCommand(SaveDishRequest Request, Guid AccountId) : ICommand;
