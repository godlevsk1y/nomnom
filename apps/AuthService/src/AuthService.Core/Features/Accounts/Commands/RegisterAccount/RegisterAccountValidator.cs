using System.Text.Json;
using AuthService.Core.Validation;
using AuthService.Domain.Models;
using AuthService.Domain.Validation;
using AuthService.Domain.ValueObjects;
using FluentValidation;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Accounts.Commands.RegisterAccount;

public class RegisterAccountValidator : AbstractValidator<RegisterAccountCommand>
{
    public RegisterAccountValidator()
    {
        RuleFor(command => command.FirstName)
            .MustBeValueObject(value => PersonalName.Create(value, nameof(RegisterAccountCommand.FirstName)));
        RuleFor(command => command.LastName)
            .MustBeValueObject(value => PersonalName.Create(value, nameof(RegisterAccountCommand.LastName)));
        RuleFor(command => command.Login).MustBeValueObject(Login.Create);
        RuleFor(command => command.Password).Custom((password, context) =>
        {
            var result = PasswordRules.Validate(password, nameof(RegisterAccountCommand.Password));
            if (result.IsFailure)
            {
                context.AddFailure(JsonSerializer.Serialize(result.Error));
            }
        });
        RuleFor(command => command.Role)
            .Must(role => role is nameof(AccountRole.Chef) or nameof(AccountRole.Manager))
            .WithError(Error.Validation(new ErrorMessage("account.role.invalid",
                "Для регистрации доступны роли Chef и Manager.", nameof(RegisterAccountCommand.Role))));
        RuleFor(command => command.PasswordConfirmation)
            .Must((command, confirmation) => !string.IsNullOrEmpty(confirmation) && confirmation == command.Password)
            .WithError(Error.Validation(new ErrorMessage("account.password_confirmation.mismatch",
                "Подтверждение пароля должно совпадать с паролем.", nameof(RegisterAccountCommand.PasswordConfirmation))));
    }
}
