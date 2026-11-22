using AuthService.Contracts.Accounts;
using Desktop.Services.Authentication;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Authentication;

internal sealed class RegistrationViewModel(AuthApiClient authApi, string login) : OperationViewModel
{
    private string _firstName = string.Empty;
    private string _lastName = string.Empty;
    private string _login = login;
    private string _role = "Chef";

    public string FirstName
    {
        get => _firstName;
        set => Change(ref _firstName, value);
    }

    public string LastName
    {
        get => _lastName;
        set => Change(ref _lastName, value);
    }

    public string Login
    {
        get => _login;
        set => Change(ref _login, value);
    }

    public string Role
    {
        get => _role;
        set => Change(ref _role, value);
    }

    public Task<AccountDto?> RegisterAsync(string password, string confirmation) => RunAsync<AccountDto>(async () =>
    {
        if (string.IsNullOrWhiteSpace(FirstName) || string.IsNullOrWhiteSpace(LastName) ||
            string.IsNullOrWhiteSpace(Login) || string.IsNullOrEmpty(password) || string.IsNullOrEmpty(confirmation))
        {
            Message = "Заполните все поля регистрации.";
            return null;
        }

        if (password != confirmation)
        {
            Message = "Подтверждение пароля должно совпадать с паролем.";
            return null;
        }

        var registration = new RegisterAccountRequest(FirstName, LastName, Login, password, confirmation, Role);
        return await authApi.RegisterAsync(registration, CancellationToken.None);
    });
}
