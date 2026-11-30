using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.ValueObjects;

public sealed record PreparationText
{
    public const int MaxLength = 20_000;
    public string Value { get; }

    private PreparationText(string value) => Value = value;

    public static Result<PreparationText, Error> Create(string? value)
    {
        value = value?.Trim();
        if (string.IsNullOrEmpty(value) || value.Contains('\0') || value.EnumerateRunes().Count() > MaxLength)
        {
            return Error.Validation(new ErrorMessage("recipe.preparation_text.invalid",
                "Укажите текст приготовления длиной от 1 до 20 000 символов."));
        }

        return new PreparationText(value);
    }
}
