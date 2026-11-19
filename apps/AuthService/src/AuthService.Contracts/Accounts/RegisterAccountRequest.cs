namespace AuthService.Contracts.Accounts;

public record RegisterAccountRequest(
    string? FirstName,
    string? LastName,
    string? Login,
    string? Password,
    string? PasswordConfirmation,
    string? Role = "Chef");
