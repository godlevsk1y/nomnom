using AuthService.Contracts.Accounts;

namespace Desktop.ViewModels;

public sealed class AccountEditor(AccountDto account)
{
    internal AccountDto Saved { get; set; } = account;

    public string FirstName { get; set; } = account.FirstName;
    public string LastName { get; set; } = account.LastName;
    public string Login { get; set; } = account.Login;
    private RoleOption role = RoleOption.Roles.First(option => option.Value == account.Role);

    public RoleOption Role
    {
        get => role;
        set
        {
            if (value is not null)
                role = value;
        }
    }

    public string DraftValues => $"{FirstName}\n{LastName}\n{Login}\n{Role.Label}";

    internal UpdateAccountRequest ToRequest() => new(FirstName, LastName, Login, Role.Value);
}
