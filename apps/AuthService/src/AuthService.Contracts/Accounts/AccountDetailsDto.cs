namespace AuthService.Contracts.Accounts;

public sealed record AccountDetailsDto(
    Guid Id,
    string Login,
    string FirstName,
    string LastName,
    string Role,
    string State,
    string? Patronymic,
    DateOnly? BirthDate,
    string? PhoneNumber,
    string? Address);
