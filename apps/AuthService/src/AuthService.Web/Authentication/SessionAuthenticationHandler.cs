using System.Security.Claims;
using System.Text.Encodings.Web;
using AuthService.Contracts.Sessions;
using AuthService.Core.Features.Sessions;
using AuthService.Core.Features.Sessions.Queries.GetCurrentSession;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace AuthService.Web.Authentication;

public sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IQueryHandler<GetCurrentSessionQuery, Result<SessionResponse, Error>> handler
) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Session";
    private Error? _error;

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return AuthenticateResult.NoResult();
        }

        var tokenHash = SessionBearerToken.ReadHash(Request);
        if (tokenHash is null)
        {
            return AuthenticateResult.NoResult();
        }

        var result = await handler.Handle(new GetCurrentSessionQuery(tokenHash), Context.RequestAborted);
        if (result.IsFailure)
        {
            _error = result.Error;
            return AuthenticateResult.Fail("Session authentication failed.");
        }

        var session = result.Value;
        Context.Features.Set(session);
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, session.AccountId.ToString()),
            new Claim(ClaimTypes.Name, $"{session.FirstName} {session.LastName}"),
            new Claim(ClaimTypes.Role, session.Role),
            new Claim("session_id", session.SessionId.ToString()),
        ], SchemeName);

        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var error = _error ?? SessionErrors.Invalid();
        if (error.Type == ErrorType.Unauthorized)
        {
            Response.Headers.WWWAuthenticate = "Bearer";
        }

        return EndpointResults.Error(error).ExecuteAsync(Context);
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties) =>
        EndpointResults.Error(Error.Forbidden(
            new ErrorMessage("session.forbidden", "Недостаточно прав для этой операции.")))
            .ExecuteAsync(Context);
}
