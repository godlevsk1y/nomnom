using CatalogService.Contracts.Products;
using CatalogService.Domain.ValueObjects;
using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Features.Products;

internal sealed record ProductInput(ProductName Name, ProductNutrients Nutrients)
{
    public static Result<ProductInput, Error> Validate(SaveProductRequest request)
    {
        if (request.Name?.Contains('\0') is true)
        {
            return Error.Validation(new ErrorMessage("catalog.name.invalid",
                "Укажите название длиной от 1 до 200 символов в одной строке."));
        }

        var name = ProductName.Create(request.Name);
        if (name.IsFailure)
        {
            return name.Error;
        }

        if (request.Protein is not { } protein)
        {
            return ProductErrors.NutrientRequired(nameof(request.Protein));
        }

        if (request.Fat is not { } fat)
        {
            return ProductErrors.NutrientRequired(nameof(request.Fat));
        }

        if (request.Carbohydrates is not { } carbohydrates)
        {
            return ProductErrors.NutrientRequired(nameof(request.Carbohydrates));
        }

        return ProductNutrients.Create(protein, fat, carbohydrates)
            .Map(nutrients => new ProductInput(name.Value, nutrients));
    }
}
