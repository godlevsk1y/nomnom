namespace AuthService.Contracts.Accounts;

public record LoginResponse(string Token, DateTime ExpiresAt, AccountDto Account);
