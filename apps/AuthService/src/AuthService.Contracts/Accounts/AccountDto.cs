namespace AuthService.Contracts.Accounts;

public record AccountDto(Guid Id, string Login, string FirstName, string LastName, string Role, string State);
