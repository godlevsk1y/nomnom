using AuthService.Contracts.Accounts;
using Desktop.Models.Accounts;

namespace Desktop.ViewModels.Accounts;

internal sealed class AccountFieldsViewModel(AccountDto? account = null)
{
    public string FirstName { get; set; } = account?.FirstName ?? string.Empty;
    public string LastName { get; set; } = account?.LastName ?? string.Empty;
    public string Login { get; set; } = account?.Login ?? string.Empty;
    public string Role { get; set; } = account?.Role ?? AccountRole.Chef;

    public IReadOnlyList<AccountRole> Roles => AccountRole.All;

    public UpdateAccountRequest ToUpdate() => new(FirstName, LastName, Login, Role);

    public CreateAccountRequest ToCreate(string password, string confirmation) =>
        new(FirstName, LastName, Login, password, confirmation, Role);
}
