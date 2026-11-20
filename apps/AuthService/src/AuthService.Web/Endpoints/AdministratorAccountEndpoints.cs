using AuthService.Contracts.Accounts;
using AuthService.Core.Features.Accounts.Commands.CreateAccount;
using AuthService.Core.Features.Accounts.Queries.GetAccountDetails;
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
        accounts.MapGet("/{accountId:guid}", GetAccountDetailsAsync);
        return app;
    }

    private static async Task<IResult> CreateAccountAsync(
        CreateAccountRequest request,
        ICommandHandler<CreateAccountCommand, AccountDetailsDto> handler,
        CancellationToken cancellationToken)
    {
        var command = new CreateAccountCommand(
            request.FirstName, request.LastName, request.Login,
            request.Password, request.PasswordConfirmation, request.Role,
            request.Patronymic, request.BirthDate, request.PhoneNumber, request.Address);

        var result = await handler.Handle(command, cancellationToken);
        return result.IsFailure
            ? EndpointResults.Error(result.Error)
            : EndpointResults.Created($"/accounts/{result.Value.Id}", result.Value);
    }

    private static async Task<IResult> GetAccountDetailsAsync(
        Guid accountId,
        IQueryHandler<GetAccountDetailsQuery, Result<AccountDetailsDto, Error>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.Handle(new GetAccountDetailsQuery(accountId), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }
}
