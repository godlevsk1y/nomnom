using AuthService.Domain.Models;

namespace AuthService.Core.Features.Accounts.Commands.RegisterAccount;

public record RegisterAccountCommand(
    string? FirstName,
    string? LastName,
    string? Login,
    string? Password,
    string? PasswordConfirmation,
    string? Role = nameof(AccountRole.Chef))
    : AccountCreationCommand(FirstName, LastName, Login, Password, PasswordConfirmation, Role);
