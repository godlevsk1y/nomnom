using System.Text.Json;
using AuthService.Core.Validation;
using AuthService.Domain.Validation;
using FluentValidation;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Accounts.Commands.ReplaceAccountPassword;

public sealed class ReplaceAccountPasswordValidator : AbstractValidator<ReplaceAccountPasswordCommand>
{
    public ReplaceAccountPasswordValidator()
    {
        RuleFor(command => command.Password).Custom((password, context) =>
        {
            var result = PasswordRules.Validate(password, nameof(ReplaceAccountPasswordCommand.Password));
            if (result.IsFailure)
            {
                context.AddFailure(JsonSerializer.Serialize(result.Error));
            }
        });
        RuleFor(command => command.PasswordConfirmation)
            .Must((command, confirmation) => !string.IsNullOrEmpty(confirmation) && confirmation == command.Password)
            .WithError(Error.Validation(new ErrorMessage("account.password_confirmation.mismatch",
                "Подтверждение пароля должно совпадать с паролем.",
                nameof(ReplaceAccountPasswordCommand.PasswordConfirmation))));
    }
}
