using Desktop.Models.Sessions;
using Desktop.Services.Sessions;
using Desktop.ViewModels.Common;

namespace Desktop.ViewModels.Main;

internal sealed class MainWindowViewModel(AccountSessionService sessions, SignedInSession session) : OperationViewModel
{
    public string FullName { get; } = $"{session.Account.FirstName} {session.Account.LastName}";

    public string Role { get; } = session.Account.Role switch
    {
        "Administrator" => "Администратор",
        "Chef" => "Шеф-повар",
        "Manager" => "Менеджер",
        _ => session.Account.Role
    };

    public Task<string?> SignOutAsync() => RunAsync(async () =>
        await sessions.SignOutAsync(session.Token, CancellationToken.None));
}
