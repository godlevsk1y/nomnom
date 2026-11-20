namespace AuthService.Domain.ValueObjects;

public sealed record Profile(
    Name Name,
    string? Patronymic,
    DateOnly? BirthDate,
    string? PhoneNumber,
    string? Address);
