using AuthService.Domain.Models;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Accounts;

public static class AccountErrors
{
    public static Error InvalidCredentials() => Error.Unauthorized(
        new ErrorMessage("account.credentials.invalid", "Неверный логин или пароль"));

    public static Error PersistenceUnavailable() => Error.ServiceUnavailable(
        new ErrorMessage("account.persistence.unavailable", "Сервис Accounts временно недоступен. Повторите запрос позже."));

    public static Error LoginUnavailable() => Error.Conflict(
        new ErrorMessage("account.login.unavailable", "Этот логин уже занят.", nameof(Account.Login)));
}
