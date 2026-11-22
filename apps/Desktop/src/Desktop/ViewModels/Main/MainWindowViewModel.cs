using Desktop.Models.Accounts;
using Desktop.Services.Authentication;
using Desktop.Services.Sessions;
using Desktop.ViewModels.Accounts;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Main;

internal sealed class MainWindowViewModel(
    AccountSessionService sessions, AuthApiClient api, string token, Guid accountId,
    string firstName, string lastName, string role) : OperationViewModel
{
    public string FullName
    {
        get;
        private set => Change(ref field, value);
    } = $"{firstName} {lastName}";

    public string Role
    {
        get;
        private set => Change(ref field, value);
    } = AccountRole.GetName(role);

    public bool CanManageUsers => role == AccountRole.Administrator;

    public AccountManagementViewModel CreateAccountManagement(CancellationToken windowClosed) =>
        new(api, token, accountId, windowClosed);

    public void UpdateCurrentAccount(string firstName, string lastName, string role)
    {
        FullName = $"{firstName} {lastName}";
        Role = AccountRole.GetName(role);
    }

    public string EndSession(string message)
    {
        try
        {
            sessions.ClearSavedSession();
            return message;
        }
        catch (SessionStorageException exception)
        {
            return $"{message} {exception.Message}";
        }
    }

    public Task<string?> SignOutAsync() => RunAsync(async () =>
        await sessions.SignOutAsync(token, CancellationToken.None));
}
