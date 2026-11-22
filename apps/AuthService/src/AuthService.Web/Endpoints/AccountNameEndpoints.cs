using AuthService.Contracts.Accounts;
using AuthService.Core.Features.Accounts.Queries.GetAccountName;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace AuthService.Web.Endpoints;

internal static class AccountNameEndpoints
{
    internal static void MapAccountNameEndpoints(this WebApplication app) =>
        app.MapGet("/internal/account-names/{accountId:guid}", GetAccountNameAsync)
            .RequireAuthorization()
            .ExcludeFromDescription();

    private static async Task<IResult> GetAccountNameAsync(
        Guid accountId, IQueryHandler<GetAccountNameQuery, Result<AccountNameDto, Error>> handler,
        HttpContext context, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var result = await handler.Handle(new GetAccountNameQuery(accountId), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }
}
