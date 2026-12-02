using System.Net.Http;
using Desktop.Models.Accounts;
using Desktop.Services.Authentication;
using Desktop.Services.Catalog;
using Desktop.Services.Files;
using Desktop.Services.Http;
using Desktop.Services.Sessions;
using Desktop.ViewModels.Accounts;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Main;

internal sealed class MainWindowViewModel(
    AccountSessionService sessions, AuthApiClient api, HttpClient catalogHttpClient, HttpClient fileHttpClient,
    string token, Guid accountId, string firstName, string lastName, string role) : OperationViewModel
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

    public string RoleCode
    {
        get;
        private set => Change(ref field, value);
    } = role;

    public bool CanManageUsers => RoleCode == AccountRole.Administrator;
    public bool CanManageCatalog => RoleCode is AccountRole.Administrator or AccountRole.Manager;
    public bool CanManageRecipes => RoleCode == AccountRole.Administrator;

    public AccountManagementViewModel CreateAccountManagement(CancellationToken windowClosed) =>
        new(api, token, accountId, windowClosed);

    public (CatalogApiClient Catalog, FileApiClient Files) CreateCatalogClients(
        CancellationToken windowClosed, Action<string> endSession)
    {
        var session = new ApiSession(api, token, windowClosed);
        session.SessionEnded += endSession;
        session.RoleRefreshed += UpdateRole;
        session.AccessMessageChanged += message => Message = message;
        return (new CatalogApiClient(catalogHttpClient, session), new FileApiClient(fileHttpClient, session));
    }

    public void UpdateCurrentAccount(string firstName, string lastName, string role)
    {
        FullName = $"{firstName} {lastName}";
        UpdateRole(role);
    }

    private void UpdateRole(string role)
    {
        Role = AccountRole.GetName(role);
        RoleCode = role;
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
