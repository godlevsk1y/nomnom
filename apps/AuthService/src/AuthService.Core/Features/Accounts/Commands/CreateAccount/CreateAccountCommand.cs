namespace AuthService.Core.Features.Accounts.Commands.CreateAccount;

public sealed record CreateAccountCommand(
    string? FirstName,
    string? LastName,
    string? Login,
    string? Password,
    string? PasswordConfirmation,
    string? Role,
    string? Patronymic,
    DateOnly? BirthDate,
    string? PhoneNumber,
    string? Address)
    : AccountCreationCommand(FirstName, LastName, Login, Password, PasswordConfirmation, Role);
