using AuthService.Contracts.Accounts;
using AuthService.Domain.Models;
using AuthService.Domain.ValueObjects;
using CSharpFunctionalExtensions;
using FluentValidation;
using Godleback.Shared.Core.Extensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Database;
using Godleback.Shared.Kernel.Errors;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace AuthService.Core.Features.Accounts.Commands.RegisterAccount;

public partial class RegisterAccountHandler : ICommandHandler<RegisterAccountCommand, AccountDto>
{
    private readonly IAccountsRepository _accountsRepository;
    private readonly ITransactionManager _transactionManager;
    private readonly IPasswordHasher<Account> _passwordHasher;
    private readonly ILogger<RegisterAccountHandler> _logger;
    private readonly IValidator<RegisterAccountCommand> _validator;

    public RegisterAccountHandler(
        IAccountsRepository accountsRepository,
        ITransactionManager transactionManager,
        IPasswordHasher<Account> passwordHasher,
        ILogger<RegisterAccountHandler> logger,
        IValidator<RegisterAccountCommand> validator)
    {
        _accountsRepository = accountsRepository;
        _transactionManager = transactionManager;
        _passwordHasher = passwordHasher;
        _logger = logger;
        _validator = validator;
    }

    public async Task<Result<AccountDto, Error>> Handle(
        RegisterAccountCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await _validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
        {
            return validationResult.ToError();
        }

        var account = Account.Create(Login.Create(command.Login).Value,
            PersonalName.Create(command.FirstName, nameof(command.FirstName)).Value,
            PersonalName.Create(command.LastName, nameof(command.LastName)).Value, Enum.Parse<AccountRole>(command.Role!));
        account.SetPasswordHash(_passwordHasher.HashPassword(account, command.Password!));
        await _accountsRepository.AddAsync(account, cancellationToken);

        var saveResult = await _transactionManager.SaveChangesAsync(cancellationToken);
        if (saveResult.IsFailure)
        {
            return saveResult.Error;
        }

        LogAccountRegistered(account.Id);
        return new AccountDto(account.Id, account.Login.Value, account.FirstName.Value, account.LastName.Value,
            account.Role.ToString(), account.State.ToString());
    }

    [LoggerMessage(LogLevel.Information, "Account {AccountId} registered")]
    private partial void LogAccountRegistered(Guid accountId);
}
