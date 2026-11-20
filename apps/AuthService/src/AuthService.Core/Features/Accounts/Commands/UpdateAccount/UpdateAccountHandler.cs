using AuthService.Contracts.Accounts;
using AuthService.Domain.Models;
using AuthService.Domain.ValueObjects;
using CSharpFunctionalExtensions;
using FluentValidation;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Database;
using Godleback.Shared.Core.Extensions;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Accounts.Commands.UpdateAccount;

public sealed class UpdateAccountHandler(
    IAccountsRepository accountsRepository,
    ITransactionManager transactionManager,
    IValidator<UpdateAccountCommand> validator)
    : ICommandHandler<UpdateAccountCommand, AccountDto>
{
    public async Task<Result<AccountDto, Error>> Handle(
        UpdateAccountCommand command, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(command, cancellationToken);
        if (!validation.IsValid)
        {
            return validation.ToError();
        }

        var login = Login.Create(command.Login).Value;
        var name = Name.Create(command.FirstName, command.LastName).Value;
        var role = Enum.Parse<AccountRole>(command.Role!);

        return await transactionManager.ExecuteAsync<AccountDto>(async token =>
        {
            await accountsRepository.LockActiveAdministratorChangesAsync(token);
            var account = await accountsRepository.FindActiveByIdForUpdateAsync(command.AccountId, token);
            if (account is null)
            {
                return AccountErrors.NotFound();
            }

            var hasOtherActiveAdministrator = await accountsRepository.HasOtherActiveAdministratorAsync(account.Id, token);
            if (!account.TryReplaceDetails(login, name, role, hasOtherActiveAdministrator))
            {
                return AccountErrors.LastActiveAdministrator();
            }

            var save = await transactionManager.SaveChangesAsync(token);
            if (save.IsFailure)
            {
                return save.Error;
            }

            return new AccountDto(account.Id, account.Login.Value, account.Name.FirstName,
                account.Name.LastName, account.Role.ToString(), account.State.ToString());
        }, cancellationToken);
    }
}
