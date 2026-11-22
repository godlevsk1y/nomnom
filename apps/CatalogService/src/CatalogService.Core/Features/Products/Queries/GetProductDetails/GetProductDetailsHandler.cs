using System.Data.Common;
using CatalogService.Contracts.Products;
using CatalogService.Core.Database;
using CSharpFunctionalExtensions;
using Dapper;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace CatalogService.Core.Features.Products.Queries.GetProductDetails;

public sealed partial class GetProductDetailsHandler(
    IDbConnectionFactory connectionFactory, ILogger<GetProductDetailsHandler> logger)
    : IQueryHandler<GetProductDetailsQuery, Result<ProductDto, Error>>
{
    public async Task<Result<ProductDto, Error>> Handle(
        GetProductDetailsQuery query, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT id, name, protein, fat, carbohydrates
            FROM products
            WHERE id = @ProductId AND deleted_at IS NULL
            """;

        try
        {
            using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(sql, new { query.ProductId }, cancellationToken: cancellationToken);
            var product = await connection.QuerySingleOrDefaultAsync<ProductDto>(command);
            return product is null ? ProductErrors.NotFound() : product;
        }
        catch (Exception exception)
            when (exception is DbException { IsTransient: true } or TimeoutException)
        {
            LogLookupFailed(exception.GetType().Name);
            return ProductErrors.PersistenceUnavailable();
        }
    }

    [LoggerMessage(LogLevel.Error, "Product details lookup failed ({ExceptionType})")]
    private partial void LogLookupFailed(string exceptionType);
}
