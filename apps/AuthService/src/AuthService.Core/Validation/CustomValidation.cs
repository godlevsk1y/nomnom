using System.Text.Json;
using CSharpFunctionalExtensions;
using FluentValidation;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Validation;

public static class CustomValidation
{
    public static IRuleBuilderOptionsConditions<T, TElement> MustBeValueObject<T, TElement, TValueObject>(
        this IRuleBuilder<T, TElement> ruleBuilder,
        Func<TElement, Result<TValueObject, Error>> factoryMethod) => ruleBuilder.Custom((value, context) =>
        {
            var result = factoryMethod(value);
            if (result.IsFailure)
            {
                context.AddFailure(JsonSerializer.Serialize(result.Error));
            }
        });

    public static IRuleBuilderOptions<T, TProperty> WithError<T, TProperty>(
        this IRuleBuilderOptions<T, TProperty> rule, Error error) =>
        rule.WithMessage(JsonSerializer.Serialize(error));
}
