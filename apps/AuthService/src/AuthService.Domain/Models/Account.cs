using AuthService.Domain.ValueObjects;

namespace AuthService.Domain.Models;

public class Account
{
    public Guid Id { get; private set; }
    public Login Login { get; private set; } = null!;
    public string PasswordHash { get; private set; } = null!;
    public Name Name { get; private set; } = null!;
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

    public void SetPasswordHash(string passwordHash) => PasswordHash = passwordHash;
}
