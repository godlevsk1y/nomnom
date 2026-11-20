using Godleback.Shared.Core.Abstractions;

namespace AuthService.Core.Features.Accounts.Commands.LoginAccount;

public record LoginAccountCommand(string? Login, string? Password) : ICommand;
