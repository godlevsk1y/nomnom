using System.Text.Json;
using AuthService.Domain.Models;
using FluentValidation;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Accounts.Commands.CreateAccount;

public sealed class CreateAccountValidator : AccountCreationValidator<CreateAccountCommand>
{
    public CreateAccountValidator() : base(
        role => role is nameof(AccountRole.Chef) or nameof(AccountRole.Manager) or nameof(AccountRole.Administrator),
        "Укажите роль Chef, Manager или Administrator.")
    {
        RuleFor(command => command.FirstName).Custom(RejectNullCharacter);
        RuleFor(command => command.LastName).Custom(RejectNullCharacter);
        RuleFor(command => command.Patronymic).Custom(RejectNullCharacter);
        RuleFor(command => command.PhoneNumber).Custom(RejectNullCharacter);
        RuleFor(command => command.Address).Custom(RejectNullCharacter);
    }

    private static void RejectNullCharacter(string? value, ValidationContext<CreateAccountCommand> context)
    {
        if (value?.Contains('\0') is true)
        {
            var error = Error.Validation(new ErrorMessage(
                "account.profile.invalid_text", "Удалите нулевой символ.", context.PropertyPath));
            context.AddFailure(JsonSerializer.Serialize(error));
        }
    }
}
