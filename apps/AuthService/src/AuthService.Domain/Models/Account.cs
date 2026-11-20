using AuthService.Domain.ValueObjects;

namespace AuthService.Domain.Models;

public class Account
{
    public Guid Id { get; private set; }
    public Login Login { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public Name Name { get; private set; } = null!;
    public string? Patronymic { get; private set; }
    public DateOnly? BirthDate { get; private set; }
    public string? PhoneNumber { get; private set; }
    public string? Address { get; private set; }
    public AccountRole Role { get; private set; }
    public AccountState State { get; private set; }

    private Account() { } // EF Core

    public static Account Create(Login login, Name name, AccountRole role) => new()
    {
        Id = Guid.NewGuid(),
        Login = login,
        Name = name,
        Role = role,
        State = AccountState.Active,
    };

    public void ReplaceDetails(Login login, Name name, AccountRole role,
        string? patronymic, DateOnly? birthDate, string? phoneNumber, string? address)
    {
        Login = login;
        Name = name;
        Role = role;
        Patronymic = patronymic;
        BirthDate = birthDate;
        PhoneNumber = phoneNumber;
        Address = address;
    }

    public void SetPasswordHash(string passwordHash) => PasswordHash = passwordHash;
}
