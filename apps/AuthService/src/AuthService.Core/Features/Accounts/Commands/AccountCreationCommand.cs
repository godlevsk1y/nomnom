using Godleback.Shared.Core.Abstractions;

namespace AuthService.Core.Features.Accounts.Commands;

public abstract record AccountCreationCommand(
    string? FirstName,
    string? LastName,
    string? Login,
    string? Password,
    string? PasswordConfirmation,
    string? Role) : ICommand;
