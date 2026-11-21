namespace Desktop.Contracts.Accounts;

public sealed record ReplaceAccountPasswordRequest(string? Password, string? PasswordConfirmation);
