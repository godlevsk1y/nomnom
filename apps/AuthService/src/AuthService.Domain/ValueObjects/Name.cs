using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Domain.ValueObjects;

public sealed record Name
{
    public string FirstName { get; }
    public string LastName { get; }

    private Name(string firstName, string lastName)
    {
        FirstName = firstName;
        LastName = lastName;
    }

    public static Result<Name, Error> Create(string? firstName, string? lastName)
    {
        List<ErrorMessage> errors = [];
        if (string.IsNullOrWhiteSpace(firstName))
        {
            errors.Add(new ErrorMessage("account.name.required", "Укажите имя.", nameof(FirstName)));
        }
        if (string.IsNullOrWhiteSpace(lastName))
        {
            errors.Add(new ErrorMessage("account.name.required", "Укажите фамилию.", nameof(LastName)));
        }
        if (errors.Count > 0)
        {
            return Error.Validation(errors);
        }

        return new Name(firstName!.Trim(), lastName!.Trim());
    }
}
