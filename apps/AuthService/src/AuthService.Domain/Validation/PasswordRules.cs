using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Domain.Validation;

public static class PasswordRules
{
    public static UnitResult<Error> Validate(string? password, string field)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 6 ||
            !password.Any(char.IsUpper) || !password.Any(char.IsDigit) || !password.Any("!@#$%^".Contains))
        {
            return Error.Validation(new ErrorMessage("account.password.invalid",
                "Пароль должен содержать минимум 6 символов, заглавную букву, цифру и один из символов ! @ # $ % ^.",
                field));
        }

        return UnitResult.Success<Error>();
    }
}
