using System.Net;
using AuthService.Contracts.Accounts;
using AuthService.Contracts.Sessions;
using Desktop.Services.Authentication;
using Desktop.Services.Sessions;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Authentication;

internal sealed class LoginViewModel : OperationViewModel
{
    private readonly AccountSessionService _sessions;
    private string _login;

    public LoginViewModel(AccountSessionService sessions, string login = "", string message = "")
    {
        _sessions = sessions;
        _login = login;
        Message = message;
    }

    public string Login
    {
        get => _login;
        set => Change(ref _login, value);
    }

    public bool CanRetry
    {
        get;
        private set => Change(ref field, value);
    }

    public Task<(string Token, SessionResponse Session)?> RestoreAsync() => RunAsync(async () =>
    {
        CanRetry = false;
        try
        {
            return await _sessions.RestoreAsync(CancellationToken.None);
        }
        catch (AuthApiException exception) when (exception.StatusCode != HttpStatusCode.Unauthorized)
        {
            CanRetry = true;
            throw;
        }
    });

    public Task<LoginResponse?> SignInAsync(string password) => RunAsync(async () =>
    {
        if (string.IsNullOrWhiteSpace(Login) || string.IsNullOrEmpty(password))
        {
            Message = "Введите логин и пароль.";
            return null;
        }

        return await _sessions.SignInAsync(new LoginRequest(Login, password), CancellationToken.None);
    });
}
