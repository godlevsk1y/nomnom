using AuthService.Domain.Models;
using AuthService.Domain.ValueObjects;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Database;
using Godleback.Shared.Kernel.Errors;
using Microsoft.AspNetCore.Identity;

namespace AuthService.Core.Features.Accounts.Commands;

public sealed class AccountCreator(
    IAccountsRepository accountsRepository,
    ITransactionManager transactionManager,
    IPasswordHasher<Account> passwordHasher)
{
    public async Task<Result<Account, Error>> CreateAsync(
        AccountCreationCommand validatedCommand,
        ProfileDetails? profile,
        CancellationToken cancellationToken)
    {
        var login = Login.Create(validatedCommand.Login).Value;
        var name = Name.Create(validatedCommand.FirstName, validatedCommand.LastName).Value;
        var role = Enum.Parse<AccountRole>(validatedCommand.Role!);
        var account = Account.Create(login, name, role, profile);
        account.SetPasswordHash(passwordHasher.HashPassword(account, validatedCommand.Password!));

        await accountsRepository.AddAsync(account, cancellationToken);
        var saveResult = await transactionManager.SaveChangesAsync(cancellationToken);
        return saveResult.IsFailure ? saveResult.Error : account;
    }
}
