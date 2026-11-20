namespace AuthService.Contracts.Accounts;

public sealed record CreateAccountRequest(
    string? FirstName,
    string? LastName,
    string? Login,
    string? Password,
    string? PasswordConfirmation,
    string? Role = "Chef",
    string? Patronymic = null,
    DateOnly? BirthDate = null,
    string? PhoneNumber = null,
    string? Address = null);
