using System.Numerics;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.ValueObjects;

public sealed record NutritionAmount
{
    private static readonly BigInteger MaxDecimalMantissa = new(decimal.MaxValue);

    public BigInteger Numerator { get; }
    public BigInteger Denominator { get; }

    internal NutritionAmount(BigInteger numerator, BigInteger denominator)
    {
        var commonFactor = BigInteger.GreatestCommonDivisor(numerator, denominator);
        Numerator = numerator / commonFactor;
        Denominator = denominator / commonFactor;
    }

    public Result<decimal, Error> RoundToHundredths()
    {
        var mantissa = BigInteger.DivRem(Numerator * 100, Denominator, out var remainder);
        if (2 * remainder >= Denominator)
        {
            mantissa++;
        }

        // Remove trailing zeroes if the rounded value needs a smaller decimal scale.
        var scale = 100m;
        while (mantissa > MaxDecimalMantissa && scale > 1 && mantissa % 10 == 0)
        {
            mantissa /= 10;
            scale /= 10;
        }

        if (mantissa > MaxDecimalMantissa)
        {
            return Error.Internal(new ErrorMessage("dish.nutrition.overflow",
                "Пищевая ценность блюда превышает предел расчёта."));
        }

        return (decimal)mantissa / scale;
    }
}
