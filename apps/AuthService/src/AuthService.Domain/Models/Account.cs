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

    public bool TryReplaceDetails(Login login, Profile profile, AccountRole role, bool hasOtherActiveAdministrator)
    {
        if (Role == AccountRole.Administrator && role != AccountRole.Administrator && !hasOtherActiveAdministrator)
        {
            return false;
        }

        Login = login;
        Name = profile.Name;
        Role = role;
        Patronymic = profile.Patronymic;
        BirthDate = profile.BirthDate;
        PhoneNumber = profile.PhoneNumber;
        Address = profile.Address;
        return true;
    }

    public void SetPasswordHash(string passwordHash) => PasswordHash = passwordHash;
}
