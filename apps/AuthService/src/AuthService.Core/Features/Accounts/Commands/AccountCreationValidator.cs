using System.Text.Json;
using AuthService.Core.Validation;
using AuthService.Domain.Validation;
using AuthService.Domain.ValueObjects;
using FluentValidation;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Accounts.Commands;

public abstract class AccountCreationValidator<TCommand> : AbstractValidator<TCommand>
    where TCommand : AccountCreationCommand
{
    protected AccountCreationValidator(Func<string?, bool> isRoleAllowed, string roleErrorMessage)
    {
        RuleFor(command => command)
            .MustBeValueObject(command => Name.Create(command.FirstName, command.LastName));
        RuleFor(command => command.Login).MustBeValueObject(Login.Create);
        RuleFor(command => command.Password).Custom((password, context) =>
        {
            var result = PasswordRules.Validate(password, nameof(AccountCreationCommand.Password));
            if (result.IsFailure)
            {
                context.AddFailure(JsonSerializer.Serialize(result.Error));
            }
        });
        RuleFor(command => command.Role)
            .Must(role => isRoleAllowed(role))
            .WithError(Error.Validation(new ErrorMessage("account.role.invalid",
                roleErrorMessage, nameof(AccountCreationCommand.Role))));
        RuleFor(command => command.PasswordConfirmation)
            .Must((command, confirmation) => !string.IsNullOrEmpty(confirmation) && confirmation == command.Password)
            .WithError(Error.Validation(new ErrorMessage("account.password_confirmation.mismatch",
                "Подтверждение пароля должно совпадать с паролем.", nameof(AccountCreationCommand.PasswordConfirmation))));
    }
}
