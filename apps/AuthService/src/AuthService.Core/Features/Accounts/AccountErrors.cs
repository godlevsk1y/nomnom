using AuthService.Domain.Models;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Accounts;

public static class AccountErrors
{
    public static Error LoginUnavailable() => Error.Conflict(
        new ErrorMessage("account.login.unavailable", "Этот логин уже занят.", nameof(Account.Login)));
}
