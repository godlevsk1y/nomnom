namespace AuthService.Contracts.Accounts;

public sealed record ReplaceAccountPasswordRequest(string? Password, string? PasswordConfirmation);
