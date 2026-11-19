using AuthService.Domain.ValueObjects;

namespace AuthService.Domain.Models;

public class Account
{
    public Guid Id { get; private set; }
    public Login Login { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public PersonalName FirstName { get; private set; } = null!;
    public PersonalName LastName { get; private set; } = null!;
    public AccountRole Role { get; private set; }
    public AccountState State { get; private set; }

    private Account() { } // EF Core

    public static Account Create(Login login, PersonalName firstName, PersonalName lastName, AccountRole role) => new()
    {
        Id = Guid.NewGuid(),
        Login = login,
        FirstName = firstName,
        LastName = lastName,
        Role = role,
        State = AccountState.Active,
    };

    public void SetPasswordHash(string passwordHash) => PasswordHash = passwordHash;
}
