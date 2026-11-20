using AuthService.Domain.Models;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Accounts;

public static class AccountErrors
{
    public static Error NotFound() => Error.NotFound(
        new ErrorMessage("account.not_found", "Учётная запись не найдена."));

    public static Error InvalidCredentials() => Error.Unauthorized(
        new ErrorMessage("account.credentials.invalid", "Неверный логин или пароль"));

    public static Error PersistenceUnavailable() => Error.ServiceUnavailable(
        new ErrorMessage("account.persistence.unavailable", "Сервис Accounts временно недоступен. Повторите запрос позже."));

    public static Error LastActiveAdministrator() => Error.Conflict(
        new ErrorMessage("account.administrator.last_active", "Нельзя изменить роль последнего активного администратора."));

    public static Error CannotDeleteLastActiveAdministrator() => Error.Conflict(
        new ErrorMessage("account.administrator.last_active", "Нельзя удалить последнего активного администратора."));

    public static Error LoginUnavailable() => Error.Conflict(
        new ErrorMessage("account.login.unavailable", "Этот логин уже занят.", nameof(Account.Login)));
}
