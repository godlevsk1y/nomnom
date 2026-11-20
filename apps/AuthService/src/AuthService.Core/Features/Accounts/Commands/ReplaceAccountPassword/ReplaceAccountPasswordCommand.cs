using Godleback.Shared.Core.Abstractions;

namespace AuthService.Core.Features.Accounts.Commands.ReplaceAccountPassword;

public sealed record ReplaceAccountPasswordCommand(
    Guid AccountId, string? Password, string? PasswordConfirmation) : ICommand;
