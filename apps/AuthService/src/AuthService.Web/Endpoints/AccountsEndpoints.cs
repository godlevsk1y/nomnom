using AuthService.Contracts.Accounts;
using AuthService.Core.Features.Accounts.Commands.RegisterAccount;
using AuthService.Core.Features.Accounts.Commands.LoginAccount;
using AuthService.Web.Configuration;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;
using Microsoft.AspNetCore.Mvc;

namespace AuthService.Web.Endpoints;

public static class AccountsEndpoints
{
    public static WebApplication MapAccountsEndpoints(this WebApplication app)
    {
        app.MapPost("register", RegisterAccountAsync)
            .AllowAnonymous()
            .RequireRateLimiting(RegistrationRateLimitOptions.PolicyName);
        
        app.MapPost("login", LoginAsync)
            .AllowAnonymous()
            .RequireRateLimiting(LoginRateLimitOptions.PolicyName);
        
        return app;
    }

    private static async Task<IResult> LoginAsync(
        [FromBody] LoginRequest request,
        [FromServices] ICommandHandler<LoginAccountCommand, LoginResponse> handler,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        var command = new LoginAccountCommand(request.Login, request.Password);

        var result = await handler.Handle(command, cancellationToken);
        if (result.IsFailure)
        {
            if (result.Error.Type == ErrorType.Unauthorized)
            {
                context.Response.Headers.WWWAuthenticate = "Bearer";
            }
            return EndpointResults.Error(result.Error);
        }

        context.Response.Headers.CacheControl = "no-store";
        return EndpointResults.Ok(result.Value);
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
