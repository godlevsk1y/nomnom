using AuthService.Contracts.Accounts;
using AuthService.Core.Features.Accounts.Commands.CreateAccount;
using AuthService.Core.Features.Accounts.Commands.DeleteAccount;
using AuthService.Core.Features.Accounts.Commands.ReplaceAccountPassword;
using AuthService.Core.Features.Accounts.Commands.UpdateAccount;
using AuthService.Core.Features.Accounts.Queries.GetAccountDetails;
using AuthService.Core.Features.Accounts.Queries.ListAccounts;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;
using IResult = Microsoft.AspNetCore.Http.IResult;

namespace AuthService.Web.Endpoints;

public static class AdministratorAccountEndpoints
{
    public static WebApplication MapAdministratorAccountEndpoints(this WebApplication app)
    {
        var accounts = app.MapGroup("/accounts")
            .RequireAuthorization(policy => policy.RequireRole("Administrator"));

        accounts.MapPost("", CreateAccountAsync);
        accounts.MapGet("", ListAccountsAsync);
        accounts.MapGet("/{accountId:guid}", GetAccountDetailsAsync);
        accounts.MapPut("/{accountId:guid}", UpdateAccountAsync);
        accounts.MapPut("/{accountId:guid}/password", ReplaceAccountPasswordAsync);
        accounts.MapDelete("/{accountId:guid}", DeleteAccountAsync);
        return app;
    }

    private static async Task<IResult> CreateAccountAsync(
        CreateAccountRequest request,
        ICommandHandler<CreateAccountCommand, AccountDto> handler,
        CancellationToken cancellationToken)
    {
        var command = new CreateAccountCommand(
            request.FirstName, request.LastName, request.Login,
            request.Password, request.PasswordConfirmation, request.Role);

        var result = await handler.Handle(command, cancellationToken);
        return result.IsFailure
            ? EndpointResults.Error(result.Error)
            : EndpointResults.Created($"/accounts/{result.Value.Id}", result.Value);
    }

    private static async Task<IResult> UpdateAccountAsync(
        Guid accountId,
        UpdateAccountRequest request,
        ICommandHandler<UpdateAccountCommand, AccountDto> handler,
        CancellationToken cancellationToken)
    {
        var command = new UpdateAccountCommand(accountId, request.FirstName, request.LastName, request.Login,
            request.Role);

        var result = await handler.Handle(command, cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> ReplaceAccountPasswordAsync(
        Guid accountId,
        ReplaceAccountPasswordRequest request,
        ICommandHandler<ReplaceAccountPasswordCommand, ReplaceAccountPasswordResponse> handler,
        CancellationToken cancellationToken)
    {
        var command = new ReplaceAccountPasswordCommand(accountId, request.Password, request.PasswordConfirmation);
        var result = await handler.Handle(command, cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> DeleteAccountAsync(
        Guid accountId,
        ICommandHandler<DeleteAccountCommand, DeleteAccountResponse> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new DeleteAccountCommand(accountId), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> ListAccountsAsync(
        IQueryHandler<ListAccountsQuery, Result<AccountPageDto, Error>> handler,
        CancellationToken cancellationToken,
        int page = 1,
        int pageSize = 20,
        string? search = null,
        string? role = null)
    {
        var result = await handler.Handle(new ListAccountsQuery(page, pageSize, search, role), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }

    private static async Task<IResult> GetAccountDetailsAsync(
        Guid accountId,
        IQueryHandler<GetAccountDetailsQuery, Result<AccountDto, Error>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new GetAccountDetailsQuery(accountId), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }
}
