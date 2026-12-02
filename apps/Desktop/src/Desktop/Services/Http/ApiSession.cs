using System.Net;
using System.Net.Http;
using Desktop.Models.Accounts;
using Desktop.Services.Authentication;

namespace Desktop.Services.Http;

internal sealed class ApiSession(AuthApiClient authApi, string token, CancellationToken sessionClosed)
{
    public event Action<string>? SessionEnded;
    public event Action<string>? RoleRefreshed;
    public event Action<string>? AccessMessageChanged;

    public HttpRequestMessage CreateRequest(HttpMethod method, string path) =>
        ApiClient.CreateAuthorizedRequest(method, path, token);

    public Task RefreshRoleAsync() => RefreshAccessAsync();

    public async Task<T> SendAsync<T>(ApiClient api, HttpRequestMessage request, HttpStatusCode successStatus) where T : class
    {
        sessionClosed.ThrowIfCancellationRequested();
        AccessMessageChanged?.Invoke(string.Empty);
        try
        {
            var result = await api.SendAsync<T>(request, successStatus, sessionClosed);
            sessionClosed.ThrowIfCancellationRequested();
            return result;
        }
        catch (ApiException exception)
        {
            sessionClosed.ThrowIfCancellationRequested();
            if (exception.StatusCode == HttpStatusCode.Unauthorized)
                SessionEnded?.Invoke(exception.Message);
            else if (exception.StatusCode == HttpStatusCode.Forbidden)
                await RefreshAccessAsync(exception);

            throw;
        }
    }

    private async Task RefreshAccessAsync(ApiException? denial = null)
    {
        sessionClosed.ThrowIfCancellationRequested();
        AccessMessageChanged?.Invoke(denial?.Message ?? string.Empty);
        try
        {
            var session = await authApi.GetCurrentSessionAsync(token, sessionClosed);
            sessionClosed.ThrowIfCancellationRequested();
            RoleRefreshed?.Invoke(session.Role);
        }
        catch (ApiException exception)
        {
            sessionClosed.ThrowIfCancellationRequested();
            if (exception.StatusCode == HttpStatusCode.Unauthorized)
                SessionEnded?.Invoke(exception.Message);
            else if (denial is not null)
            {
                AccessMessageChanged?.Invoke($"{denial.Message} {exception.Message}");
                if (denial.CurrentRole is AccountRole.Administrator or AccountRole.Manager or AccountRole.Chef)
                    RoleRefreshed?.Invoke(denial.CurrentRole);
            }

            if (denial is null)
                throw;
        }
    }
}
