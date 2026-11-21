using System.IO;
using System.Net;
using System.Security.Cryptography;
using Desktop.Services;

namespace Desktop.ViewModels;

internal sealed class SignInViewModel
    : ViewModel
{
    private readonly AccountsApi api;
    private readonly SessionTokenStore store;
    private bool busy;
    private bool checkRequired = true;
    private bool clearRequired;
    private bool storageReadFailed;
    private string clearReason = "";
    private string message = "";
    private string login = "";

    public SignInViewModel(AccountsApi api, SessionTokenStore store)
    {
        this.api = api;
        this.store = store;
        SignInCommand = new(password => SignInAsync(password as string ?? ""), _ => CanSignIn);
        RetryCommand = Command.CreateAsync(CheckSavedSessionAsync, () => !busy && ShowRetry);
        DiscardCommand = Command.CreateAsync(DiscardUnreadableSessionAsync, () => !busy && ShowDiscard);
    }

    public event Action<MainViewModel?>? ScreenChanged;
    public MainViewModel? Main { get; private set; }
    public Command SignInCommand { get; }
    public Command RetryCommand { get; }
    public Command DiscardCommand { get; }
    public string Login { get => login; set => Set(ref login, value); }
    public string Message { get => message; private set => Set(ref message, value); }
    public bool CanSignIn => !busy && !checkRequired && !clearRequired;
    public bool ShowDiscard => storageReadFailed;
    public bool ShowRetry => checkRequired || clearRequired;
    public string RetryLabel => clearRequired ? "Повторить удаление сеанса" : "Повторить проверку сеанса";

    public async Task CheckSavedSessionAsync()
    {
        SetBusy(true);
        try
        {
            if (clearRequired)
            {
                await ClearSavedSessionAsync(clearReason);
                return;
            }

            storageReadFailed = false;
            Message = "Проверяем сохранённый сеанс…";
            string? token;
            try
            {
                token = await Task.Run(store.Read);
            }
            catch (Exception exception) when (StorageError(exception))
            {
                storageReadFailed = true;
                Message = $"Не удалось прочитать сохранённый сеанс. {StorageReason(exception)}";
                return;
            }

            if (token is null)
            {
                checkRequired = false;
                Message = "";
                return;
            }

            var result = await api.GetSessionAsync(token);
            if (result.Value is { } session)
            {
                checkRequired = false;
                OpenMain(token, new Identity(session.AccountId, session.FirstName, session.LastName, session.Role));
            }
            else if (result.Failure is { Status: HttpStatusCode.Unauthorized } expired)
            {
                checkRequired = false;
                await ClearSavedSessionAsync(expired.Text);
            }
            else
            {
                Message = result.Failure!.Text;
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task SignInAsync(string password)
    {
        if (string.IsNullOrWhiteSpace(Login) || password.Length == 0)
        {
            Message = "Введите логин и пароль.";
            return;
        }

        SetBusy(true);
        Message = "Выполняем вход…";
        try
        {
            var result = await api.LoginAsync(Login, password);
            if (result.Value is not { } signedIn)
            {
                Message = result.Failure!.Text;
                return;
            }

            var warning = "";
            try
            {
                await Task.Run(() => store.Save(signedIn.Token));
            }
            catch (Exception exception) when (StorageError(exception))
            {
                warning = $"Не удалось сохранить сеанс. {StorageReason(exception)} После перезапуска потребуется вход.";
            }

            OpenMain(signedIn.Token, Identity.FromAccount(signedIn.Account), warning);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void OpenMain(string token, Identity identity, string warning = "")
    {
        Main = new MainViewModel(api, this, token, identity, warning);
        ScreenChanged?.Invoke(Main);
    }

    public async Task EndSessionAsync(MainViewModel main, string reason, bool revokeOnServer = false)
    {
        if (Main != main)
            return;

        Main = null;
        main.Close();
        Login = "";
        Message = reason;
        SetBusy(true);
        ScreenChanged?.Invoke(null);
        try
        {
            await ClearSavedSessionAsync(reason);
            if (revokeOnServer)
            {
                var result = await api.LogoutAsync(main.Token);
                if (result.Failure is { Status: not HttpStatusCode.Unauthorized })
                {
                    const string warning = "Не удалось подтвердить выход на сервере.";
                    clearReason += $"\n{warning}";
                    Message += $"\n{warning}";
                }
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task DiscardUnreadableSessionAsync()
    {
        SetBusy(true);
        try
        {
            storageReadFailed = false;
            checkRequired = false;
            await ClearSavedSessionAsync("Войдите снова.");
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task ClearSavedSessionAsync(string reason)
    {
        clearReason = reason;
        try
        {
            await Task.Run(store.Clear);
            clearRequired = false;
            Message = reason;
        }
        catch (Exception exception) when (StorageError(exception))
        {
            clearRequired = true;
            Message = $"{reason}\nНе удалось удалить сохранённый сеанс. {StorageReason(exception)}";
        }
    }

    private void SetBusy(bool value)
    {
        busy = value;
        Notify(nameof(CanSignIn));
        Notify(nameof(ShowRetry));
        Notify(nameof(ShowDiscard));
        Notify(nameof(RetryLabel));
        SignInCommand.Refresh();
        RetryCommand.Refresh();
        DiscardCommand.Refresh();
    }

    private static string StorageReason(Exception exception) => exception switch
    {
        KeychainException { Status: -25308 } => "Keychain заблокирован или требует подтверждения доступа.",
        KeychainException { Status: -128 } => "Пользователь отменил доступ к Keychain.",
        KeychainException keychain => $"Keychain вернул код {keychain.Status}.",
        UnauthorizedAccessException => "Операционная система запретила доступ к хранилищу.",
        CryptographicException => "DPAPI не смог обработать зашифрованные данные текущего пользователя.",
        _ => "Хранилище сеансов недоступно.",
    };

    private static bool StorageError(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or CryptographicException;
}
