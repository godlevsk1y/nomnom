using Godleback.Shared.Kernel.Errors;

namespace AuthService.Contracts.Communication;

public static class CommunicationErrors
{
    public static Error InvalidResponse() => Error.Internal(new ErrorMessage(
        "auth.invalid_response", "Сервис Accounts вернул некорректный ответ."));

    public static Error Timeout() => Error.ServiceUnavailable(new ErrorMessage(
        "auth.timeout", "Сервис Accounts не ответил за отведённое время. Сохранение не подтверждено."));

    public static Error ServiceUnavailable() => Error.ServiceUnavailable(new ErrorMessage(
        "auth.unavailable", "Сервис Accounts недоступен. Сохранение не подтверждено."));
}
