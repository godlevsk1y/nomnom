using System.Net;
using Desktop.Models.Sessions;
using Desktop.Services.Authentication;

namespace Desktop.Services.Sessions;

internal sealed class AccountSessionService(AuthApiClient authApi, SessionTokenStore tokenStore)
{
    public async Task<SignedInSession?> RestoreAsync(CancellationToken cancellationToken)
    {
        var token = tokenStore.Read();
        if (token is null)
            return null;

        try
        {
            var account = await authApi.GetCurrentAccountAsync(token, cancellationToken);
            return new SignedInSession(token, account);
        }
        catch (AuthApiException exception) when (exception.StatusCode == HttpStatusCode.Unauthorized)
        {
            tokenStore.Clear();
            throw;
        }
    }

    public async Task<SignedInSession> SignInAsync(string login, string password, CancellationToken cancellationToken)
    {
        var session = await authApi.SignInAsync(login, password, cancellationToken);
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

    private async Task<bool> TryRevokeAsync(string token, CancellationToken cancellationToken)
    {
        try
        {
            await authApi.SignOutAsync(token, cancellationToken);
            return true;
        }
        catch (AuthApiException)
        {
            return false;
        }
    }
}
