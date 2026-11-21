using System.Net;
using AuthService.Contracts.Accounts;
using Desktop.Services;

namespace Desktop.ViewModels;

internal sealed record Identity(Guid Id, string FirstName, string LastName, string Role)
{
    public static Identity FromAccount(AccountDto account) =>
        new(account.Id, account.FirstName, account.LastName, account.Role);
}

public sealed record RoleOption(string? Value, string Label)
{
    internal static IReadOnlyList<RoleOption> Roles { get; } =
        [new("Administrator", "Администратор"), new("Manager", "Менеджер"), new("Chef", "Шеф-повар")];

    internal static string LabelFor(string role) => Roles.First(option => option.Value == role).Label;
}

internal sealed class MainViewModel : ViewModel
{
    private const string AccountsSection = "Пользователи";
    private readonly AccountsApi api;
    private readonly SignInViewModel signIn;
    private Identity identity;
    private string section = "Продукты";
    private string message;
    private bool accessNeedsRetry;
    private bool checkingAccess;
    private bool adminAccessDenied;
    private int accessCheckVersion;

    public MainViewModel(AccountsApi api, SignInViewModel signIn, string token, Identity identity, string warning)
    {
        this.api = api;
        this.signIn = signIn;
        this.identity = identity;
        Token = token;
        message = warning;
        Accounts = new AccountsViewModel(api, this);
        NavigateCommand = new(parameter => NavigateAsync((string)parameter!), parameter =>
            parameter is string target && target != section && (!Accounts.IsWriting || target == AccountsSection) &&
            (target != AccountsSection || CanManageAccounts));
        SignOutCommand = Command.CreateAsync(() => signIn.EndSessionAsync(this, "Вы вышли из NomNom.", true));
        RetryAccessCommand = Command.CreateAsync(() => CheckAccessAsync(), () => AccessNeedsRetry && !checkingAccess);
        Accounts.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(AccountsViewModel.IsWriting))
                NavigateCommand.Refresh();
        };
    }

    internal string Token { get; }
    internal bool IsCurrent => signIn.Main == this;
    internal Guid AccountId => identity.Id;
    internal bool CanManageAccounts => IsCurrent && ShowAccountsTab && !AccessNeedsRetry && !checkingAccess;
    public AccountsViewModel Accounts { get; }
    public Command NavigateCommand { get; }
    public Command SignOutCommand { get; }
    public Command RetryAccessCommand { get; }
    public bool IsAdministrator => identity.Role == "Administrator";
    public bool ShowAccountsTab => IsAdministrator && !adminAccessDenied;
    public string DisplayName => $"{identity.FirstName} {identity.LastName}";
    public string RoleLabel => RoleOption.LabelFor(identity.Role);
    public string Section => section;
    public bool ShowAccounts => section == AccountsSection;
    public bool ShowCatalog => !ShowAccounts;
    public bool AccessNeedsRetry { get => accessNeedsRetry; private set => Set(ref accessNeedsRetry, value); }
    public string Message { get => message; private set => Set(ref message, value); }

    public void Close() => Accounts.Close();

    public Task EndSessionAsync(string reason) => signIn.EndSessionAsync(this, reason);

    public void UpdateIdentity(AccountDto account) => ChangeIdentity(Identity.FromAccount(account));

    public async Task<bool> HandleAccessFailureAsync(ApiFailure failure)
    {
        if (!IsCurrent)
            return true;

        switch (failure.Status)
        {
            case HttpStatusCode.Unauthorized:
                await EndSessionAsync(failure.Text);
                return true;
            case HttpStatusCode.Forbidden:
                if (!adminAccessDenied)
                {
                    adminAccessDenied = true;
                    Notify(nameof(ShowAccountsTab));
                    Accounts.LoseAccess();
                    if (ShowAccounts)
                        SetSection("Продукты");
                    Message = failure.Text;
                    await CheckAccessAsync(failure.Text);
                }
                return true;
            default:
                return false;
        }
    }

    private async Task CheckAccessAsync(string? denial = null)
    {
        if (checkingAccess && denial is null)
            return;
        var request = ++accessCheckVersion;
        checkingAccess = true;
        RefreshAccess();
        var result = await api.GetSessionAsync(Token);
        if (!IsCurrent || request != accessCheckVersion)
            return;
        checkingAccess = false;

        if (result.Value is { } value)
        {
            if (AccessNeedsRetry && !adminAccessDenied)
                Message = "";
            AccessNeedsRetry = false;
            adminAccessDenied = false;
            ChangeIdentity(new Identity(value.AccountId, value.FirstName, value.LastName, value.Role));
        }
        else if (result.Failure is { Status: HttpStatusCode.Unauthorized } expired)
        {
            await EndSessionAsync(expired.Text);
        }
        else
        {
            AccessNeedsRetry = true;
            Message = denial is null ? result.Failure!.Text : $"{denial}\n{result.Failure!.Text}";
        }

        RefreshAccess();
    }

    private void ChangeIdentity(Identity value)
    {
        var hadAccess = IsAdministrator;
        identity = value;
        Notify(nameof(DisplayName));
        Notify(nameof(RoleLabel));
        Notify(nameof(ShowAccountsTab));

        if (hadAccess && !IsAdministrator)
        {
            Accounts.LoseAccess();
            if (ShowAccounts)
                SetSection("Продукты");
            Message = "Роль изменилась. Управление аккаунтами доступно администратору.";
        }
        RefreshAccess();
    }

    private void RefreshAccess()
    {
        RetryAccessCommand.Refresh();
        NavigateCommand.Refresh();
        Accounts.RefreshCommands();
    }

    private Task NavigateAsync(string target)
    {
        Accounts.Close();
        SetSection(target);
        return ShowAccounts ? Accounts.OpenAsync() : CheckAccessAsync();
    }

    private void SetSection(string target)
    {
        Set(ref section, target, nameof(Section));
        Notify(nameof(ShowAccounts));
        Notify(nameof(ShowCatalog));
        NavigateCommand.Refresh();
    }
}
