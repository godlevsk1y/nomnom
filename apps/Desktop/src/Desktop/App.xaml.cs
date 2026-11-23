using System.Net.Http;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using AuthService.Contracts.Accounts;
using AuthService.Contracts.Sessions;
using Desktop.Services.Authentication;
using Desktop.Services.Files;
using Desktop.Services.Sessions;
using Desktop.ViewModels.Authentication;
using Desktop.ViewModels.Main;
using Desktop.Views.Authentication;
using Desktop.Views.Main;

namespace Desktop;

public partial class App : Application
{
    private readonly HttpClient _authHttpClient = CreateHttpClient("http://localhost/api/auth/");
    private readonly HttpClient _catalogHttpClient = CreateHttpClient("http://localhost/api/catalog/");
    private readonly HttpClient _fileHttpClient = CreateHttpClient("http://localhost/api/file/");

    private readonly AuthApiClient _authApi;
    private readonly AccountSessionService _sessions;

    public App()
    {
        // LibreWPF preview.69 leaves the synchronization context unset during macOS input events.
        if (OperatingSystem.IsMacOS() && SynchronizationContext.Current is null)
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher));

        _authApi = new AuthApiClient(_authHttpClient);
        _sessions = new AccountSessionService(_authApi, new SessionTokenStore());
    }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var login = new LoginViewModel(_sessions);
        var session = await login.RestoreAsync();
        if (session is { } restored)
            ShowMain(restored.Token, restored.Session);
        else
            ShowWindow(new LoginWindow(login));
    }

    internal void ShowLogin(string login = "", string message = "") =>
        ShowWindow(new LoginWindow(new LoginViewModel(_sessions, login, message)));

    internal void ShowRegistration(string login) =>
        ShowWindow(new RegistrationWindow(new RegistrationViewModel(_authApi, login)));

    internal void ShowMain(LoginResponse login) =>
        ShowMain(login.Token, login.Account.Id, login.Account.FirstName, login.Account.LastName, login.Account.Role);

    internal void ShowMain(string token, SessionResponse session) =>
        ShowMain(token, session.AccountId, session.FirstName, session.LastName, session.Role);

    private void ShowMain(string token, Guid accountId, string firstName, string lastName, string role) =>
        ShowWindow(new MainWindow(new MainWindowViewModel(
            _sessions, _authApi, _catalogHttpClient, token, accountId, firstName, lastName, role),
            new FileApiClient(_fileHttpClient)));

    private static HttpClient CreateHttpClient(string baseAddress) => new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    })
    {
        BaseAddress = new Uri(baseAddress),
        Timeout = TimeSpan.FromSeconds(10)
    };

    private void ShowWindow(Window window)
    {
        var previous = MainWindow;
        MainWindow = window;
        window.Show();
        if (previous != window)
            previous?.Close();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _authHttpClient.Dispose();
        _catalogHttpClient.Dispose();
        _fileHttpClient.Dispose();
        base.OnExit(e);
    }
}
