using AuthService.Domain.Models;
using Godleback.Shared.Core.Abstractions;

namespace AuthService.Core.Features.Accounts.Commands.RegisterAccount;

public record RegisterAccountCommand(
    string? FirstName,
    string? LastName,
    string? Login,
    string? Password,
    string? PasswordConfirmation,
    string? Role = nameof(AccountRole.Chef)) : ICommand;
