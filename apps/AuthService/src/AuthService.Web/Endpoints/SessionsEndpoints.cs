using AuthService.Contracts.Sessions;
using AuthService.Core.Features.Sessions;
using AuthService.Core.Features.Sessions.Commands.LogoutSession;
using AuthService.Web.Authentication;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Framework.Results;

namespace AuthService.Web.Endpoints;

public static class SessionsEndpoints
{
    public static WebApplication MapSessionsEndpoints(this WebApplication app)
    {
        app.MapGet("session", (HttpContext context) =>
            {
                context.Response.Headers.CacheControl = "no-store";
                return EndpointResults.Ok(context.Features.Get<SessionResponse>()!);
            })
            .RequireAuthorization();

        app.MapDelete("session", LogoutAsync)
            .AllowAnonymous();

        return app;
    }

    private static async Task<IResult> LogoutAsync(
        HttpContext context,
        ICommandHandler<LogoutSessionCommand, LogoutResponse> handler,
        CancellationToken cancellationToken)
    {
        var tokenHash = SessionBearerToken.ReadHash(context.Request);
        if (tokenHash is null)
        {
            context.Response.Headers.WWWAuthenticate = "Bearer";
            return EndpointResults.Error(SessionErrors.Invalid());
        }

        var result = await handler.Handle(new LogoutSessionCommand(tokenHash), cancellationToken);
        return result.IsFailure ? EndpointResults.Error(result.Error) : EndpointResults.Ok(result.Value);
    }
}
