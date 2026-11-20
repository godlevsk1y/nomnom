using AuthService.Contracts.Accounts;
using CSharpFunctionalExtensions;
using FluentValidation;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Extensions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace AuthService.Core.Features.Accounts.Commands.CreateAccount;

public sealed partial class CreateAccountHandler(
    AccountCreator accountCreator,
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

        var result = await accountCreator.CreateAsync(command, cancellationToken);
        if (result.IsFailure)
        {
            return result.Error;
        }

        var account = result.Value;
        LogAccountCreated(account.Id);
        return account;
    }

    [LoggerMessage(LogLevel.Information, "Account {AccountId} created by an Administrator")]
    private partial void LogAccountCreated(Guid accountId);
}
