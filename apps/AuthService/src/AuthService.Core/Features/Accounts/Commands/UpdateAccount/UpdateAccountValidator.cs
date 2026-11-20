using AuthService.Core.Validation;
using AuthService.Domain.ValueObjects;
using FluentValidation;

namespace AuthService.Core.Features.Accounts.Commands.UpdateAccount;

public sealed class UpdateAccountValidator : AbstractValidator<UpdateAccountCommand>
{
    public UpdateAccountValidator()
    {
        RuleFor(command => command)
            .MustBeValueObject(command => Name.Create(command.FirstName, command.LastName));
        RuleFor(command => command.Login).MustBeValueObject(Login.Create);
        RuleFor(command => command.Role).MustBeAccountRole(nameof(UpdateAccountCommand.Role));
        RuleFor(command => command.FirstName).RejectNullCharacter("account.name.invalid_text");
        RuleFor(command => command.LastName).RejectNullCharacter("account.name.invalid_text");
        RuleFor(command => command.Patronymic).RejectNullCharacter("account.profile.invalid_text");
        RuleFor(command => command.PhoneNumber).RejectNullCharacter("account.profile.invalid_text");
        RuleFor(command => command.Address).RejectNullCharacter("account.profile.invalid_text");
    }
}
