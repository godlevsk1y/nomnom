using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.Text.Json;
using AuthService.Contracts.Accounts;
using AuthService.Contracts.Sessions;
using CSharpFunctionalExtensions;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace AuthService.Contracts.Communication.Http;

internal sealed partial class HttpCommunicationService : IAuthServiceCommunication
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<HttpCommunicationService> _logger;

    public HttpCommunicationService(HttpClient httpClient, ILogger<HttpCommunicationService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<Result<AccountDto, Error>> RegisterAccountAsync(
        RegisterAccountRequest request, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync("register", request, cancellationToken);
            
            var envelope = await response.Content.ReadFromJsonAsync<Envelope<AccountDto>>(cancellationToken);
            if (envelope is null)
            {
                return CommunicationErrors.InvalidResponse();
            }

            if (envelope.Error is { } error)
            {
                return !response.IsSuccessStatusCode && IsValidError(error, response.StatusCode)
                    ? error : CommunicationErrors.InvalidResponse();
            }

            return response.StatusCode == HttpStatusCode.Created && envelope.Result is { } account && IsValidAccount(account)
                ? account : CommunicationErrors.InvalidResponse();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogRegistrationTimeout();
            return CommunicationErrors.Timeout();
        }
        catch (HttpRequestException)
        {
            LogAccountsUnavailable();
            return CommunicationErrors.ServiceUnavailable();
        }
        catch (IOException)
        {
            LogAccountsUnavailable();
            return CommunicationErrors.ServiceUnavailable();
        }
        catch (JsonException)
        {
            return CommunicationErrors.InvalidResponse();
        }
        catch (NotSupportedException)
        {
            return CommunicationErrors.InvalidResponse();
        }
    }

    public async Task<Result<LoginResponse, Error>> LoginAccountAsync(
        LoginRequest request, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await _httpClient.PostAsJsonAsync("login", request, cancellationToken);
            var envelope = await response.Content.ReadFromJsonAsync<Envelope<LoginResponse>>(cancellationToken);
            if (envelope is null)
            {
                return CommunicationErrors.InvalidResponse();
            }

            if (envelope.Error is { } error)
            {
                return !response.IsSuccessStatusCode && IsValidError(error, response.StatusCode)
                    ? error : CommunicationErrors.InvalidResponse();
            }

            return response.StatusCode == HttpStatusCode.OK && envelope.Result is { } result &&
                   result.Token is { Length: 43 } && result.Token.All(character =>
                       char.IsAsciiLetterOrDigit(character) || character is '-' or '_') &&
                   result.ExpiresAt != default && result.Account is { } account && IsValidSignedInAccount(account)
                ? result : CommunicationErrors.InvalidResponse();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogLoginTimeout();
            return CommunicationErrors.Timeout();
        }
        catch (HttpRequestException)
        {
            LogLoginUnavailable();
            return CommunicationErrors.ServiceUnavailable();
        }
        catch (IOException)
        {
            LogLoginUnavailable();
            return CommunicationErrors.ServiceUnavailable();
        }
        catch (JsonException)
        {
            return CommunicationErrors.InvalidResponse();
        }
        catch (NotSupportedException)
        {
            return CommunicationErrors.InvalidResponse();
        }
    }

    public Task<Result<SessionResponse, Error>> GetCurrentSessionAsync(
        string token, CancellationToken cancellationToken) =>
        SendSessionRequestAsync<SessionResponse>(HttpMethod.Get, token,
            session => session.SessionId != Guid.Empty && session.AccountId != Guid.Empty &&
                       session.ExpiresAt != default && !string.IsNullOrWhiteSpace(session.Login) &&
                       !string.IsNullOrWhiteSpace(session.FirstName) && !string.IsNullOrWhiteSpace(session.LastName) &&
                       session.Role is "Chef" or "Manager" or "Administrator", cancellationToken);

    public Task<Result<LogoutResponse, Error>> LogoutSessionAsync(
        string token, CancellationToken cancellationToken) =>
        SendSessionRequestAsync<LogoutResponse>(HttpMethod.Delete, token, response => response.SignedOut, cancellationToken);

    private async Task<Result<TResponse, Error>> SendSessionRequestAsync<TResponse>(
        HttpMethod method, string token, Func<TResponse, bool> isValid, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(method, "auth/session");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await _httpClient.SendAsync(request, cancellationToken);
            var envelope = await response.Content.ReadFromJsonAsync<Envelope<TResponse>>(cancellationToken);
            if (envelope is null)
            {
                return CommunicationErrors.InvalidResponse();
            }

            if (envelope.Error is { } error)
            {
                return !response.IsSuccessStatusCode && IsValidError(error, response.StatusCode)
                    ? error : CommunicationErrors.InvalidResponse();
            }

            return response.StatusCode == HttpStatusCode.OK && envelope.Result is { } result && isValid(result)
                ? result : CommunicationErrors.InvalidResponse();
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            LogSessionTimeout();
            return CommunicationErrors.Timeout();
        }
        catch (HttpRequestException)
        {
            LogSessionUnavailable();
            return CommunicationErrors.ServiceUnavailable();
        }
        catch (IOException)
        {
            LogSessionUnavailable();
            return CommunicationErrors.ServiceUnavailable();
        }
        catch (JsonException)
        {
            return CommunicationErrors.InvalidResponse();
        }
        catch (NotSupportedException)
        {
            return CommunicationErrors.InvalidResponse();
        }
    }

    private static bool IsValidSignedInAccount(AccountDto account) =>
        account.Id != Guid.Empty && !string.IsNullOrWhiteSpace(account.Login) &&
        !string.IsNullOrWhiteSpace(account.FirstName) && !string.IsNullOrWhiteSpace(account.LastName) &&
        account.Role is "Chef" or "Manager" or "Administrator" && account.State == "Active";

    private static bool IsValidAccount(AccountDto account) =>
        account.Id != Guid.Empty && !string.IsNullOrWhiteSpace(account.Login) &&
        !string.IsNullOrWhiteSpace(account.FirstName) && !string.IsNullOrWhiteSpace(account.LastName) &&
        account.Role is "Chef" or "Manager" && account.State == "Active";

    private static bool IsValidError(Error error, HttpStatusCode status)
    {
        if (error.Messages is not { Count: > 0 } || error.Messages.Any(message =>
                message is null || string.IsNullOrWhiteSpace(message.Code) || string.IsNullOrWhiteSpace(message.Message)))
        {
            return false;
        }

        return (error.Type, (int)status) switch
        {
            (ErrorType.Validation or ErrorType.Domain, 400) => true,
            (ErrorType.BadRequest, 400 or 405 or 413 or 415) => true,
            (ErrorType.Unauthorized, 401) => true,
            (ErrorType.Forbidden, 403) => true,
            (ErrorType.NotFound, 404) => true,
            (ErrorType.Conflict, 409) => true,
            (ErrorType.TooManyRequests, 429) => true,
            (ErrorType.Internal or ErrorType.Failure, 500) => true,
            (ErrorType.ServiceUnavailable, 503) => true,
            _ => false,
        };
    }

    [LoggerMessage(LogLevel.Warning, "Accounts registration timed out; saving was not confirmed")]
    private partial void LogRegistrationTimeout();

    [LoggerMessage(LogLevel.Warning, "Accounts is unavailable; registration saving was not confirmed")]
    private partial void LogAccountsUnavailable();

    [LoggerMessage(LogLevel.Warning, "Accounts sign-in timed out; session creation was not confirmed")]
    private partial void LogLoginTimeout();

    [LoggerMessage(LogLevel.Warning, "Accounts is unavailable; session creation was not confirmed")]
    private partial void LogLoginUnavailable();

    [LoggerMessage(LogLevel.Warning, "Accounts session request timed out; its outcome was not confirmed")]
    private partial void LogSessionTimeout();

    [LoggerMessage(LogLevel.Warning, "Accounts is unavailable; the session request outcome was not confirmed")]
    private partial void LogSessionUnavailable();
}
