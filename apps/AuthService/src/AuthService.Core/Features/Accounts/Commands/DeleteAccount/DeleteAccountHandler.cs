using AuthService.Core.Features.Sessions;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Database;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Accounts.Commands.DeleteAccount;

public sealed class DeleteAccountHandler(
    IAccountsRepository accountsRepository,
    ISessionsRepository sessionsRepository,
    ITransactionManager transactionManager,
    TimeProvider timeProvider)
    : ICommandHandler<DeleteAccountCommand>
{
    public async Task<UnitResult<Error>> Handle(
        DeleteAccountCommand command, CancellationToken cancellationToken)
    {
        var result = await transactionManager.ExecuteAsync<bool>(async token =>
        {
            await accountsRepository.LockActiveAdministratorChangesAsync(token);
            var account = await accountsRepository.FindActiveByIdForUpdateAsync(command.AccountId, token);
            if (account is null)
            {
                return AccountErrors.NotFound();
            }

            var hasOtherActiveAdministrator = await accountsRepository.HasOtherActiveAdministratorAsync(account.Id, token);
            if (!account.TryMarkDeleted(timeProvider.GetUtcNow().UtcDateTime, hasOtherActiveAdministrator))
            {
                return AccountErrors.CannotDeleteLastActiveAdministrator();
            }

            await sessionsRepository.DeleteByAccountIdAsync(account.Id, token);

            var save = await transactionManager.SaveChangesAsync(token);
            if (save.IsFailure)
            {
                return save.Error;
            }

            return true;
        }, cancellationToken);

        return result.IsFailure ? UnitResult.Failure(result.Error) : UnitResult.Success<Error>();
    }
}
