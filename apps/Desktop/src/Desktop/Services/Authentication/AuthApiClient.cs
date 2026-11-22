using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using AuthService.Contracts.Accounts;
using AuthService.Contracts.Sessions;
using Desktop.Models.Accounts;
using Desktop.Services.Http;

namespace Desktop.Services.Authentication;

internal sealed partial class AuthApiClient(HttpClient httpClient)
{
    private const string InvalidResponse = "Служба авторизации вернула неожиданный ответ. Повторите попытку позже.";
    private const string ServiceUnavailable = "Не удалось связаться со службой авторизации. Повторите попытку позже.";

    private readonly ApiClient _api = new(httpClient, InvalidResponse, ServiceUnavailable);

    public async Task<LoginResponse> SignInAsync(LoginRequest credentials, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "login")
        {
            Content = JsonContent.Create(credentials)
        };

        var session = await _api.SendAsync<LoginResponse>(request, HttpStatusCode.OK, cancellationToken);
        if (session.Token is not { Length: 43 } ||
            session.Token.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_')) ||
            !IsValidAccount(session.Account))
        {
            throw new ApiException(InvalidResponse);
        }

        return session;
    }

    public async Task<AccountDto> RegisterAsync(RegisterAccountRequest registration, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "register")
        {
            Content = JsonContent.Create(registration)
        };

        try
        {
            return await ReadAccountAsync(request, HttpStatusCode.Created, cancellationToken);
        }
        catch (ApiException exception) when (exception.OutcomeUnconfirmed)
        {
            throw new ApiException("Результат регистрации не подтверждён. Попробуйте войти с указанным логином, прежде чем повторять регистрацию.");
        }
    }

    public async Task<SessionResponse> GetCurrentSessionAsync(string token, CancellationToken cancellationToken)
    {
        using var request = ApiClient.CreateAuthorizedRequest(HttpMethod.Get, "session", token);
        var session = await _api.SendAsync<SessionResponse>(request, HttpStatusCode.OK, cancellationToken);
        if (!IsValidProfile(session.AccountId, session.FirstName, session.LastName, session.Role))
            throw new ApiException(InvalidResponse);

        return session;
    }

    public async Task SignOutAsync(string token, CancellationToken cancellationToken)
    {
        using var request = ApiClient.CreateAuthorizedRequest(HttpMethod.Delete, "session", token);
        var result = await _api.SendAsync<LogoutResponse>(request, HttpStatusCode.OK, cancellationToken);
        if (!result.SignedOut)
            throw new ApiException(InvalidResponse);
    }

    private static bool IsValidProfile(Guid id, string firstName, string lastName, string role) =>
        id != Guid.Empty && !string.IsNullOrWhiteSpace(firstName) && !string.IsNullOrWhiteSpace(lastName) &&
        role is AccountRole.Administrator or AccountRole.Chef or AccountRole.Manager;
}
