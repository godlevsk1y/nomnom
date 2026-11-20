using AuthService.Contracts.Accounts;
using CSharpFunctionalExtensions;
using FluentValidation;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Extensions;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Logging;

namespace AuthService.Core.Features.Accounts.Commands.RegisterAccount;

public partial class RegisterAccountHandler(
    AccountCreator accountCreator,
    ILogger<RegisterAccountHandler> logger,
    IValidator<RegisterAccountCommand> validator)
    : ICommandHandler<RegisterAccountCommand, AccountDto>
{
    public async Task<Result<AccountDto, Error>> Handle(
        RegisterAccountCommand command, CancellationToken cancellationToken)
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
        LogAccountRegistered(account.Id);
        return account;
    }

    [LoggerMessage(LogLevel.Information, "Account {AccountId} registered")]
    private partial void LogAccountRegistered(Guid accountId);
}
