using AuthService.Core.Validation;
using AuthService.Domain.Models;
using AuthService.Domain.ValueObjects;
using FluentValidation;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Accounts.Commands.UpdateAccount;

public sealed class UpdateAccountValidator : AbstractValidator<UpdateAccountCommand>
{
    public UpdateAccountValidator()
    {
        RuleFor(command => command)
            .MustBeValueObject(command => Name.Create(command.FirstName, command.LastName));
        RuleFor(command => command.Login).MustBeValueObject(Login.Create);
        RuleFor(command => command.Role)
            .Must(role => role is nameof(AccountRole.Chef) or nameof(AccountRole.Manager) or nameof(AccountRole.Administrator))
            .WithError(Error.Validation(new ErrorMessage("account.role.invalid",
                "Укажите роль Chef, Manager или Administrator.", nameof(UpdateAccountCommand.Role))));
        RuleFor(command => command.FirstName).Must(HasNoNullCharacter)
            .WithError(InvalidName(nameof(UpdateAccountCommand.FirstName)));
        RuleFor(command => command.LastName).Must(HasNoNullCharacter)
            .WithError(InvalidName(nameof(UpdateAccountCommand.LastName)));
    }

    private static bool HasNoNullCharacter(string? value) => value?.Contains('\0') != true;

    private static Error InvalidName(string field) => Error.Validation(
        new ErrorMessage("account.name.invalid_text", "Удалите нулевой символ.", field));
}
