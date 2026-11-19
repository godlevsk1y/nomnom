namespace AuthService.Core.Features.Accounts.Commands.RegisterAccount;

public record RegisteredAccount(Guid Id, string Login, string FirstName, string LastName, string Role, string State);
