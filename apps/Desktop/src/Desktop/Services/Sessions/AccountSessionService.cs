using System.Net;
using AuthService.Contracts.Accounts;
using AuthService.Contracts.Sessions;
using Desktop.Services.Authentication;
using Desktop.Services.Http;

namespace Desktop.Services.Sessions;

internal sealed class AccountSessionService(AuthApiClient authApi, SessionTokenStore tokenStore)
{
    public async Task<(string Token, SessionResponse Session)?> RestoreAsync(CancellationToken cancellationToken)
    {
        var token = tokenStore.Read();
        if (token is null)
            return null;

        try
        {
            var session = await authApi.GetCurrentSessionAsync(token, cancellationToken);
            return (token, session);
        }
        catch (ApiException exception) when (exception.StatusCode == HttpStatusCode.Unauthorized)
        {
            tokenStore.Clear();
            throw;
        }
    }

    public async Task<LoginResponse> SignInAsync(LoginRequest credentials, CancellationToken cancellationToken)
    {
        var session = await authApi.SignInAsync(credentials, cancellationToken);
        try
        {
            tokenStore.Save(session.Token);
        }
        catch (SessionStorageException)
        {
            await TryRevokeAsync(session.Token, cancellationToken);
            throw;
        }

        return session;
    }

    public async Task<string> SignOutAsync(string token, CancellationToken cancellationToken)
    {
        tokenStore.Clear();
        return await TryRevokeAsync(token, cancellationToken)
            ? string.Empty
            : "На этом устройстве выполнен выход. Завершение сеанса на сервере не подтверждено.";
    }

    public void ClearSavedSession() => tokenStore.Clear();

    private async Task<bool> TryRevokeAsync(string token, CancellationToken cancellationToken)
    {
        try
        {
            await authApi.SignOutAsync(token, cancellationToken);
            return true;
        }
        catch (ApiException)
        {
            return false;
        }
    }
}
