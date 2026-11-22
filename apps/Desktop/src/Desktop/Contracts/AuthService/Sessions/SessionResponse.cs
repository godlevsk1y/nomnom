namespace AuthService.Contracts.Sessions;

public record SessionResponse(
    Guid SessionId,
    DateTime ExpiresAt,
    Guid AccountId,
    string Login,
    string FirstName,
    string LastName,
    string Role);
