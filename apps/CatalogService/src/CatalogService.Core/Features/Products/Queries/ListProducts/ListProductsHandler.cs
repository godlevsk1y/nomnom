using System.Data.Common;
using CatalogService.Contracts.Products;
using CatalogService.Core.Database;
using CSharpFunctionalExtensions;
using Dapper;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace CatalogService.Core.Features.Products.Queries.ListProducts;

public sealed partial class ListProductsHandler(IDbConnectionFactory connectionFactory, ILogger<ListProductsHandler> logger)
    : IQueryHandler<ListProductsQuery, Result<ProductDto[], Error>>
{
    public async Task<Result<ProductDto[], Error>> Handle(ListProductsQuery query, CancellationToken cancellationToken)
    {
        var search = query.Search?.Trim();
        if (search?.Contains('\0') is true)
        {
            return Array.Empty<ProductDto>();
        }

        var pattern = string.IsNullOrEmpty(search) ? "%"
            : $"%{search.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_")}%";

        const string sql = """
            SELECT id, name, protein, fat, carbohydrates
            FROM products
            WHERE deleted_at IS NULL AND name COLLATE pg_c_utf8 ILIKE @Pattern ESCAPE '!'
            ORDER BY lower(name COLLATE pg_c_utf8), created_at NULLS FIRST, id
            """;

        try
        {
            using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            var command = new CommandDefinition(sql, new { Pattern = pattern }, cancellationToken: cancellationToken);
            var products = await connection.QueryAsync<ProductDto>(command);
            return products.ToArray();
        }
        catch (Exception exception)
            when (exception is DbException { IsTransient: true } or TimeoutException)
        {
            LogListFailed(exception.GetType().Name);
            return ProductErrors.PersistenceUnavailable();
        }
    }

    [LoggerMessage(LogLevel.Error, "Product list lookup failed ({ExceptionType})")]
    private partial void LogListFailed(string exceptionType);
}
