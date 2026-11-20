using Godleback.Shared.Core.Abstractions;

namespace AuthService.Core.Features.Accounts.Commands.UpdateAccount;

public sealed record UpdateAccountCommand(
    Guid AccountId,
    string? FirstName,
    string? LastName,
    string? Login,
    string? Role) : ICommand;
