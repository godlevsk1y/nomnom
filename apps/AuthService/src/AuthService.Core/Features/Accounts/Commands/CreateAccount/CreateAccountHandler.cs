using AuthService.Contracts.Accounts;
using AuthService.Domain.Models;
using AuthService.Domain.ValueObjects;
using CSharpFunctionalExtensions;
using FluentValidation;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Database;
using Godleback.Shared.Core.Extensions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace AuthService.Core.Features.Accounts.Commands.CreateAccount;

public sealed partial class CreateAccountHandler(
    IAccountsRepository accountsRepository,
    ITransactionManager transactionManager,
    IPasswordHasher<Account> passwordHasher,
    IValidator<CreateAccountCommand> validator,
    ILogger<CreateAccountHandler> logger)
    : ICommandHandler<CreateAccountCommand, AccountDto>
{
    public async Task<Result<AccountDto, Error>> Handle(
        CreateAccountCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
        {
            return validationResult.ToError();
        }

        var login = Login.Create(command.Login).Value;
        var name = Name.Create(command.FirstName, command.LastName).Value;
        var role = Enum.Parse<AccountRole>(command.Role!);
        var account = Account.Create(login, name, role);
        account.SetPasswordHash(passwordHasher.HashPassword(account, command.Password!));

        await accountsRepository.AddAsync(account, cancellationToken);
        var saveResult = await transactionManager.SaveChangesAsync(cancellationToken);
        if (saveResult.IsFailure)
        {
            return saveResult.Error;
        }

        LogAccountCreated(account.Id);
        return new AccountDto(account.Id, login.Value, name.FirstName, name.LastName,
            account.Role.ToString(), account.State.ToString());
    }

    [LoggerMessage(LogLevel.Information, "Account {AccountId} created by an Administrator")]
    private partial void LogAccountCreated(Guid accountId);
}
