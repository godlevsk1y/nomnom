namespace AuthService.Domain.Models;

public sealed record ProfileDetails(
    string? Patronymic = null,
    DateOnly? BirthDate = null,
    string? PhoneNumber = null,
    string? Address = null);
