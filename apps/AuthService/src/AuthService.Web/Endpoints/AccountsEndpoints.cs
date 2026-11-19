using AuthService.Contracts.Accounts;
using AuthService.Web.Configuration;
using AuthService.Core.Features.Accounts.Commands.RegisterAccount;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Framework.Results;

namespace AuthService.Web.Endpoints;

public static class AccountsEndpoints
{
    public static WebApplication MapAccountsEndpoints(this WebApplication app)
    {
        app.MapPost("/auth/register", async (
            RegisterAccountRequest request,
            ICommandHandler<RegisterAccountCommand, AccountDto> handler,
            CancellationToken cancellationToken) =>
        {
            var command = new RegisterAccountCommand(request.FirstName, request.LastName, request.Login,
                request.Password, request.PasswordConfirmation, request.Role);
            var result = await handler.Handle(command, cancellationToken);
            if (result.IsFailure)
            {
                return EndpointResults.Error(result.Error);
            }

            return EndpointResults.Created(string.Empty, result.Value);
        }).RequireRateLimiting(RegistrationRateLimitOptions.PolicyName);
        return app;
    }
}
