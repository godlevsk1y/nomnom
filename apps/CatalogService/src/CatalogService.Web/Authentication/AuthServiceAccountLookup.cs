using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using AuthService.Contracts.Communication;
using CatalogService.Core.Accounts;
using CSharpFunctionalExtensions;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Web.Authentication;

internal sealed partial class AuthServiceAccountLookup(
    HttpClient client, IHttpContextAccessor context, ILogger<AuthServiceAccountLookup> logger)
    : ICatalogAccountLookup
{
    public async Task<Result<AccountName, Error>> GetAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var authorization = context.HttpContext?.Request.Headers.Authorization.ToString();
        if (!AuthenticationHeaderValue.TryParse(authorization, out var bearer))
        {
            return CommunicationErrors.InvalidResponse();
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"internal/account-names/{accountId}");
            request.Headers.Authorization = bearer;
            using var response = await client.SendAsync(request, cancellationToken);
            var envelope = await response.Content.ReadFromJsonAsync<Envelope<AccountName>>(cancellationToken);
            if (envelope?.Error is { } error && IsValidError(error, response.StatusCode))
            {
                return error;
            }

            return response.StatusCode == HttpStatusCode.OK &&
                   envelope is { Error: null, Result: { } account } &&
                   account.Id == accountId && IsValidAccount(account)
                ? account
                : CommunicationErrors.InvalidResponse();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogLookupFailed("timeout");
            return CommunicationErrors.Timeout();
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            LogLookupFailed(exception.GetType().Name);
            return CommunicationErrors.ServiceUnavailable();
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            LogLookupFailed(exception.GetType().Name);
            return CommunicationErrors.InvalidResponse();
        }
    }

    private static bool IsValidAccount(AccountName account) => account.State switch
    {
        "Active" => !string.IsNullOrWhiteSpace(account.DisplayName),
        "Deleted" or "Missing" => account.DisplayName is null,
        _ => false,
    };

    private static bool IsValidError(Error error, HttpStatusCode status) =>
        error.Messages is { Count: > 0 } && (error.Type, status) switch
        {
            (ErrorType.Unauthorized, HttpStatusCode.Unauthorized) => true,
            (ErrorType.Internal or ErrorType.Failure, HttpStatusCode.InternalServerError) => true,
            (ErrorType.ServiceUnavailable, HttpStatusCode.ServiceUnavailable) => true,
            _ => false,
        };

    [LoggerMessage(LogLevel.Warning, "Account name lookup failed ({ExceptionType})")]
    private partial void LogLookupFailed(string exceptionType);
}
