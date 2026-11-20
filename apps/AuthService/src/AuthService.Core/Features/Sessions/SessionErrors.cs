using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Sessions;

public static class SessionErrors
{
    public static Error Invalid() => Error.Unauthorized(
        new ErrorMessage("session.invalid", "Сессия недействительна. Войдите снова."));

    public static Error Unavailable() => Error.ServiceUnavailable(
        new ErrorMessage("session.unavailable", "Не удалось проверить сессию. Повторите запрос позже."));
}
