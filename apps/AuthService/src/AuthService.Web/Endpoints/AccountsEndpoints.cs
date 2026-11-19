using AuthService.Contracts.Accounts;
using AuthService.Core.Features.Accounts.Commands.RegisterAccount;
using AuthService.Web.Configuration;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Framework.Results;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Web.Endpoints;

public static class AccountsEndpoints
{
    public static WebApplication MapAccountsEndpoints(this WebApplication app)
    {
        app.MapPost("/register", RegisterAccountAsync)
            .RequireRateLimiting(RegistrationRateLimitOptions.PolicyName);
        return app;
    }

    private static async Task<IResult> RegisterAccountAsync(
        [FromBody] RegisterAccountRequest request,
        [FromServices] ICommandHandler<RegisterAccountCommand, AccountDto> handler,
        CancellationToken cancellationToken)
    {
        var command = new RegisterAccountCommand(
            request.FirstName, 
            request.LastName, 
            request.Login,
            request.Password,
            request.PasswordConfirmation,
            request.Role
        
        );
        var result = await handler.Handle(command, cancellationToken);
        if (result.IsFailure)
        {
            return EndpointResults.Error(result.Error);
        }

        return EndpointResults.Created(string.Empty, result.Value);
    }
}
