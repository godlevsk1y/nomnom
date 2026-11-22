namespace Desktop.Models.Accounts;

internal sealed record RegistrationRequest(
    string FirstName,
    string LastName,
    string Login,
    string Password,
    string PasswordConfirmation,
    string Role);
