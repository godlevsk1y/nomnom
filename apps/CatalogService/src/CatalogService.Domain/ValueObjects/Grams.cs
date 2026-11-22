using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.ValueObjects;

public sealed record Grams
{
    public decimal Value { get; }

    private Grams(decimal value) => Value = value;

    public static Result<Grams, Error> Create(decimal value)
    {
        if (value <= 0 || decimal.Round(value, 2) != value)
        {
            return Error.Validation(new ErrorMessage("catalog.grams.invalid",
                "Укажите массу больше нуля с точностью до сотых грамма."));
        }

        return new Grams(value);
    }
}
