using System.Security.Claims;
using System.Text.Encodings.Web;
using AuthService.Contracts.Communication;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AuthService.Contracts.Authentication;

public class RemoteSessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IAuthServiceCommunication communication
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

        var tokenHash = SessionBearerToken.ReadToken(Request);
        if (tokenHash is null)
        {
            return AuthenticateResult.NoResult();
        }

        var result = await communication.GetCurrentSessionAsync(tokenHash, Context.RequestAborted);
        if (result.IsFailure)
        {
            _error = result.Error.Type == ErrorType.Unauthorized ? result.Error : SessionUnavailable();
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
        var error = _error ?? InvalidSession();

        Response.Headers.CacheControl = "no-store";

        if (error.Type == ErrorType.Unauthorized)
        {
            Response.Headers.WWWAuthenticate = "Bearer";
        }

        return EndpointResults.Error(error).ExecuteAsync(Context);
    }

    protected override Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        Response.Headers.CacheControl = "no-store";

        Response.Headers["X-Current-Role"] =
            Context.User.FindFirstValue(ClaimTypes.Role);

        var error = Error.Forbidden(
            new ErrorMessage(
                "access.forbidden",
                "Недостаточно прав для выполнения операции."));

        return EndpointResults.Error(error).ExecuteAsync(Context);
    }

    private static Error InvalidSession() =>
        Error.Unauthorized(
            new ErrorMessage(
                "session.invalid",
                "Сессия недействительна. Войдите снова."));

    private static Error SessionUnavailable() =>
        Error.ServiceUnavailable(
            new ErrorMessage(
                "session.unavailable",
                "Не удалось проверить сессию. Повторите запрос позже."));
}