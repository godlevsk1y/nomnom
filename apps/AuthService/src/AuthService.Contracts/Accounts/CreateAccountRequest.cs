namespace AuthService.Contracts.Accounts;

public sealed record CreateAccountRequest(
    string? FirstName,
    string? LastName,
    string? Login,
    string? Password,
    string? PasswordConfirmation,
    string? Role = "Chef");
