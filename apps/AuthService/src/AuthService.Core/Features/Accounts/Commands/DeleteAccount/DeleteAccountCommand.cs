using Godleback.Shared.Core.Abstractions;

namespace AuthService.Core.Features.Accounts.Commands.DeleteAccount;

public sealed record DeleteAccountCommand(Guid AccountId) : ICommand;
