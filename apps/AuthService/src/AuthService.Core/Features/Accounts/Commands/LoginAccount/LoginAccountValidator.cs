using System.Text.Json;
using AuthService.Core.Validation;
using AuthService.Domain.Validation;
using AuthService.Domain.ValueObjects;
using FluentValidation;

namespace AuthService.Core.Features.Accounts.Commands.LoginAccount;

public class LoginAccountValidator : AbstractValidator<LoginAccountCommand>
{
    public LoginAccountValidator()
    {
        RuleFor(command => command.Login)
            .MustBeValueObject(Login.Create);

        RuleFor(command => command.Password).Custom((password, context) =>
        {
            var result = PasswordRules.Validate(password, nameof(LoginAccountCommand.Password));
            if (result.IsFailure)
            {
                context.AddFailure(JsonSerializer.Serialize(result.Error));
            }
        });
    }
}
