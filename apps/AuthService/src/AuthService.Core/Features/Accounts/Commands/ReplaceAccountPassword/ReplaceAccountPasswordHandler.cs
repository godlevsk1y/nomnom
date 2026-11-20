using AuthService.Contracts.Accounts;
using AuthService.Core.Features.Sessions;
using AuthService.Domain.Models;
using CSharpFunctionalExtensions;
using FluentValidation;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Database;
using Godleback.Shared.Core.Extensions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.AspNetCore.Identity;

namespace AuthService.Core.Features.Accounts.Commands.ReplaceAccountPassword;

public sealed class ReplaceAccountPasswordHandler(
    IAccountsRepository accountsRepository,
    ISessionsRepository sessionsRepository,
    ITransactionManager transactionManager,
    IPasswordHasher<Account> passwordHasher,
    IValidator<ReplaceAccountPasswordCommand> validator)
    : ICommandHandler<ReplaceAccountPasswordCommand, ReplaceAccountPasswordResponse>
{
    public async Task<Result<ReplaceAccountPasswordResponse, Error>> Handle(
        ReplaceAccountPasswordCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        return await transactionManager.ExecuteAsync<ReplaceAccountPasswordResponse>(async token =>
        {
            var account = await accountsRepository.FindActiveByIdForUpdateAsync(command.AccountId, token);
            if (account is null)
            {
                return AccountErrors.NotFound();
            }

            account.SetPasswordHash(passwordHasher.HashPassword(account, command.Password!));
            await sessionsRepository.DeleteByAccountIdAsync(account.Id, token);

            var save = await transactionManager.SaveChangesAsync(token);
            if (save.IsFailure)
            {
                return save.Error;
            }

            return new ReplaceAccountPasswordResponse(PasswordReplaced: true);
        }, cancellationToken);
    }
}
