using AuthService.Contracts.Accounts;
using AuthService.Domain.Models;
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
    : ICommandHandler<CreateAccountCommand, AccountDetailsDto>
{
    public async Task<Result<AccountDetailsDto, Error>> Handle(
        CreateAccountCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
        {
            return validationResult.ToError();
        }

        var profile = new ProfileDetails(command.Patronymic, command.BirthDate, command.PhoneNumber, command.Address);
        var result = await accountCreator.CreateAsync(command, profile, cancellationToken);
        if (result.IsFailure)
        {
            return result.Error;
        }

        var account = result.Value;
        LogAccountCreated(account.Id);
        return new AccountDetailsDto(
            account.Id,
            account.Login.Value,
            account.Name.FirstName,
            account.Name.LastName,
            account.Role.ToString(),
            account.State.ToString(),
            account.Profile.Patronymic,
            account.Profile.BirthDate,
            account.Profile.PhoneNumber,
            account.Profile.Address);
    }

    [LoggerMessage(LogLevel.Information, "Account {AccountId} created by an Administrator")]
    private partial void LogAccountCreated(Guid accountId);
}
