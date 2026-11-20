using System.Text.Json;
using AuthService.Domain.Models;
using FluentValidation;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Validation;

internal static class AccountValidation
{
    public static void MustBeAccountRole<T>(this IRuleBuilder<T, string?> rule, string field) =>
        rule.Must(role => role is nameof(AccountRole.Chef) or nameof(AccountRole.Manager) or nameof(AccountRole.Administrator))
            .WithError(Error.Validation(new ErrorMessage(
                "account.role.invalid", "Укажите роль Chef, Manager или Administrator.", field)));

    public static void RejectNullCharacter<T>(this IRuleBuilder<T, string?> rule, string errorCode) =>
        rule.Custom((value, context) =>
        {
            if (value?.Contains('\0') is true)
            {
                var error = Error.Validation(new ErrorMessage(
                    errorCode, "Удалите нулевой символ.", context.PropertyPath));
                context.AddFailure(JsonSerializer.Serialize(error));
            }
        });
}
