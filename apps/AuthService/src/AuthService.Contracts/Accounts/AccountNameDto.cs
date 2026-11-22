namespace AuthService.Contracts.Accounts;

public sealed record AccountNameDto(Guid Id, string State, string? DisplayName);
