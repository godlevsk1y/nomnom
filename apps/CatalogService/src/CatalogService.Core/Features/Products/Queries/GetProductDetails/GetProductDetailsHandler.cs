using System.Data.Common;
using CatalogService.Contracts.Products;
using CatalogService.Core.Accounts;
using CatalogService.Core.Database;
using CSharpFunctionalExtensions;
using Dapper;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace CatalogService.Core.Features.Products.Queries.GetProductDetails;

public sealed partial class GetProductDetailsHandler(
    IDbConnectionFactory connectionFactory,
    ICatalogAccountLookup accounts,
    IProductAccountCleanup cleanup,
    ILogger<GetProductDetailsHandler> logger)
    : IQueryHandler<GetProductDetailsQuery, Result<ProductDetailsDto, Error>>
{
    public async Task<Result<ProductDetailsDto, Error>> Handle(
        GetProductDetailsQuery query, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT id, name, protein, fat, carbohydrates,
                   created_at AS CreatedAt, last_modified_at AS LastModifiedAt,
                   CASE WHEN author.account_id IS NULL THEN products.author_id END AS AuthorId,
                   CASE WHEN editor.account_id IS NULL THEN products.last_editor_id END AS LastEditorId
            FROM products
            LEFT JOIN product_account_cleanup AS author ON author.account_id = products.author_id
            LEFT JOIN product_account_cleanup AS editor ON editor.account_id = products.last_editor_id
            WHERE id = @ProductId AND deleted_at IS NULL
            """;

        ProductRow? product;
        try
        {
            using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
            product = await connection.QuerySingleOrDefaultAsync<ProductRow>(
                new CommandDefinition(sql, new { query.ProductId }, cancellationToken: cancellationToken));
        }
        catch (Exception exception)
            when (exception is DbException { IsTransient: true } or TimeoutException)
        {
            LogLookupFailed(exception.GetType().Name);
            return ProductErrors.PersistenceUnavailable();
        }

        if (product is null)
        {
            return ProductErrors.NotFound();
        }

        var author = await ResolveAccountAsync(product.AuthorId, product.CreatedAt, cancellationToken);
        var lastEditor = product.AuthorId is not null && product.AuthorId == product.LastEditorId
            ? author
            : await ResolveAccountAsync(product.LastEditorId, product.LastModifiedAt, cancellationToken);

        return new ProductDetailsDto(product.Id, product.Name, product.Protein, product.Fat, product.Carbohydrates,
            product.CreatedAt, product.LastModifiedAt, author, lastEditor);
    }

    private async Task<CatalogAccountDto> ResolveAccountAsync(Guid? id, DateTime? recordedAt, CancellationToken cancellationToken)
    {
        if (id is not { } accountId)
        {
            return recordedAt is null ? CatalogAccountDto.Unavailable() : CatalogAccountDto.Deleted();
        }

        var lookup = await accounts.GetAsync(accountId, cancellationToken);
        if (lookup.IsFailure)
        {
            return CatalogAccountDto.Unavailable();
        }

        if (lookup.Value.State == "Active")
        {
            return CatalogAccountDto.Active(lookup.Value.DisplayName!);
        }

        if (lookup.Value.State == "Missing")
        {
            try
            {
                await cleanup.ScheduleAsync(accountId, cancellationToken);
            }
            catch (Exception exception) when (exception is DbException { IsTransient: true } or TimeoutException)
            {
                LogSchedulingFailed(exception.GetType().Name);
            }
        }

        return CatalogAccountDto.Deleted();
    }

    [LoggerMessage(LogLevel.Error, "Product details lookup failed ({ExceptionType})")]
    private partial void LogLookupFailed(string exceptionType);

    [LoggerMessage(LogLevel.Error, "Product Account reference cleanup could not be scheduled ({ExceptionType})")]
    private partial void LogSchedulingFailed(string exceptionType);

    private sealed record ProductRow(Guid Id, string Name, decimal Protein, decimal Fat, decimal Carbohydrates,
        DateTime? CreatedAt, DateTime? LastModifiedAt, Guid? AuthorId, Guid? LastEditorId);
}
