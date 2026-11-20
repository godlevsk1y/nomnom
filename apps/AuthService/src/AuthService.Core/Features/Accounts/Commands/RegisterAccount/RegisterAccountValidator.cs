using AuthService.Domain.Models;

namespace AuthService.Core.Features.Accounts.Commands.RegisterAccount;

public sealed class RegisterAccountValidator() : AccountCreationValidator<RegisterAccountCommand>(
    role => role is nameof(AccountRole.Chef) or nameof(AccountRole.Manager),
    "Для регистрации доступны роли Chef и Manager.");
