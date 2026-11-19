using System.Text.RegularExpressions;
using AuthService.Domain.Models;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Domain.ValueObjects;

public sealed partial record Login
{
    public const int MinLength = 5;
    public const int MaxLength = 50;
    public string Value { get; }

    private Login(string value) => Value = value;

    public static Result<Login, Error> Create(string? value)
    {
        value = value?.Trim();
        if (string.IsNullOrEmpty(value) || value.Length is < MinLength or > MaxLength || !AllowedCharacters().IsMatch(value))
        {
            return Error.Validation(new ErrorMessage("account.login.invalid",
                "Логин должен содержать 5–50 латинских букв, цифр или символов _, -, .", nameof(Account.Login)));
        }

        return new Login(value.ToLowerInvariant());
    }

    [GeneratedRegex(@"\A[A-Za-z0-9_.-]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex AllowedCharacters();
}
