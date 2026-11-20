using System.Text.Json;
using AuthService.Core.Validation;
using AuthService.Domain.Models;
using AuthService.Domain.Validation;
using AuthService.Domain.ValueObjects;
using FluentValidation;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Accounts.Commands.CreateAccount;

public sealed class CreateAccountValidator : AbstractValidator<CreateAccountCommand>
{
    public CreateAccountValidator()
    {
        RuleFor(command => command)
            .MustBeValueObject(command => Name.Create(command.FirstName, command.LastName));
        RuleFor(command => command.Login).MustBeValueObject(Login.Create);
        RuleFor(command => command.Password).Custom((password, context) =>
        {
            var result = PasswordRules.Validate(password, nameof(CreateAccountCommand.Password));
            if (result.IsFailure)
            {
                context.AddFailure(JsonSerializer.Serialize(result.Error));
            }
        });
        RuleFor(command => command.Role)
            .Must(role => role is nameof(AccountRole.Chef) or nameof(AccountRole.Manager) or nameof(AccountRole.Administrator))
            .WithError(Error.Validation(new ErrorMessage("account.role.invalid",
                "Укажите роль Chef, Manager или Administrator.", nameof(CreateAccountCommand.Role))));
        RuleFor(command => command.PasswordConfirmation)
            .Must((command, confirmation) => !string.IsNullOrEmpty(confirmation) && confirmation == command.Password)
            .WithError(Error.Validation(new ErrorMessage("account.password_confirmation.mismatch",
                "Подтверждение пароля должно совпадать с паролем.", nameof(CreateAccountCommand.PasswordConfirmation))));
        RuleFor(command => command.FirstName).Custom(RejectNullCharacter);
        RuleFor(command => command.LastName).Custom(RejectNullCharacter);
    }

    private static void RejectNullCharacter(string? value, ValidationContext<CreateAccountCommand> context)
    {
        if (value?.Contains('\0') is true)
        {
            var error = Error.Validation(new ErrorMessage(
                "account.name.invalid_text", "Удалите нулевой символ.", context.PropertyPath));
            context.AddFailure(JsonSerializer.Serialize(error));
        }
    }
}
