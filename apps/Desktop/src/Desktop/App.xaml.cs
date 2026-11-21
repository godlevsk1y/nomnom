using System.Net.Http;
using System.Windows;
using Desktop.Services;
using Desktop.ViewModels;
using Desktop.Views;

namespace Desktop;

public partial class App : Application
{
    private HttpClient? http;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var configured = Environment.GetEnvironmentVariable("NOMNOM_SERVER_URL") ?? "http://localhost";
        if (!Uri.TryCreate(configured, UriKind.Absolute, out var server) ||
            !(server.Scheme == Uri.UriSchemeHttps || server.Scheme == Uri.UriSchemeHttp && server.IsLoopback) ||
            server.AbsolutePath != "/" || server.Query.Length != 0 || server.Fragment.Length != 0 ||
            server.UserInfo.Length != 0)
        {
            MessageBox.Show("Укажите адрес nginx без пути в NOMNOM_SERVER_URL. Для HTTP используйте localhost.", "NomNom");
            Shutdown();
            return;
        }

        http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            BaseAddress = new Uri(server, "/api/auth/"),
            Timeout = TimeSpan.FromSeconds(10),
        };
        var signIn = new SignInViewModel(new AccountsApi(http), SessionTokenStore.ForCurrentPlatform(server));
        signIn.ScreenChanged += main => ShowScreen(signIn, main);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        UiThread.Run(Dispatcher, async () =>
        {
            await signIn.CheckSavedSessionAsync();
            if (MainWindow is null)
                ShowScreen(signIn, null);
        });
    }

    private void ShowScreen(SignInViewModel signIn, MainViewModel? main)
    {
        var previous = MainWindow;
        MainWindow = main is null ? new SignInWindow(signIn) : new MainWindow(main);
        MainWindow.Show();
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        previous?.Close();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        http?.Dispose();
        base.OnExit(e);
    }
}
