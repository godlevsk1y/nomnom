using System.Text.RegularExpressions;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.ValueObjects;

public sealed partial record ProductName
{
    public string Value { get; }
    public string ComparisonKey => Value.ToUpperInvariant();

    private ProductName(string value) => Value = value;

    public static Result<ProductName, Error> Create(string? value) =>
        CatalogName.Create(value).Map(name => new ProductName(RepeatedSpaces().Replace(name.Value, " ")));

    [GeneratedRegex(" {2,}")]
    private static partial Regex RepeatedSpaces();
}
