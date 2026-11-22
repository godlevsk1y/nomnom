using Desktop.Models.Accounts;

namespace Desktop.Models.Sessions;

internal sealed record SignedInSession(string Token, AccountProfile Account);
