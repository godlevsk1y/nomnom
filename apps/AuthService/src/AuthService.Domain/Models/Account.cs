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

    // A legacy deleted Account with no timestamp stays ineligible for cleanup.
    // Otherwise, retention starts here and lasts at least 336 hours.
    public DateTime? DeletedAt { get; private set; }

    private Account() { } // EF Core

    public static Account Create(Login login, Name name, AccountRole role) => new()
    {
        Id = Guid.NewGuid(),
        Login = login,
        Name = name,
        Role = role,
        State = AccountState.Active,
    };

    public bool TryReplaceDetails(Login login, Name name, AccountRole role, bool hasOtherActiveAdministrator)
    {
        if (Role == AccountRole.Administrator && role != AccountRole.Administrator && !hasOtherActiveAdministrator)
        {
            return false;
        }

        Login = login;
        Name = name;
        Role = role;
        return true;
    }

    public bool TryMarkDeleted(DateTime deletedAtUtc, bool hasOtherActiveAdministrator)
    {
        if (State != AccountState.Active || (Role == AccountRole.Administrator && !hasOtherActiveAdministrator))
        {
            return false;
        }

        State = AccountState.Deleted;
        DeletedAt = deletedAtUtc;
        return true;
    }

    public void SetPasswordHash(string passwordHash) => PasswordHash = passwordHash;
}
