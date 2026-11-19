using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Domain.ValueObjects;

public sealed record PersonalName
{
    public string Value { get; }

    private PersonalName(string value) => Value = value;

    public static Result<PersonalName, Error> Create(string? value, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Error.Validation(new ErrorMessage("account.name.required", "Укажите имя и фамилию.", field));
        }

        return new PersonalName(value.Trim());
    }
}
