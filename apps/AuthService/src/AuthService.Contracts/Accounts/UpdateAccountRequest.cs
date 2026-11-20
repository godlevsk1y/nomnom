namespace AuthService.Contracts.Accounts;

public sealed record UpdateAccountRequest(
    string? FirstName,
    string? LastName,
    string? Login,
    string? Role,
    string? Patronymic,
    DateOnly? BirthDate,
    string? PhoneNumber,
    string? Address);
