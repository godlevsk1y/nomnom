using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.ValueObjects;

public sealed record CatalogName
{
    public const int MaxLength = 200;
    public string Value { get; }

    private CatalogName(string value) => Value = value;

    public static Result<CatalogName, Error> Create(string? value)
    {
        value = value?.Trim();
        if (string.IsNullOrEmpty(value) || value.EnumerateRunes().Count() > MaxLength ||
            value.AsSpan().IndexOfAny("\0\r\n\v\f\u0085\u2028\u2029") >= 0)
        {
            return Error.Validation(new ErrorMessage("catalog.name.invalid",
                "Укажите название длиной от 1 до 200 символов в одной строке."));
        }

        return new CatalogName(value);
    }
}
