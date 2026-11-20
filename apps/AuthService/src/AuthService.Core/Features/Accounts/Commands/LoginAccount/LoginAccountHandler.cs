using System.Security.Cryptography;
using System.Text;
using AuthService.Contracts.Accounts;
using AuthService.Core.Features.Sessions;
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

namespace AuthService.Core.Features.Accounts.Commands.LoginAccount;

public partial class LoginAccountHandler : ICommandHandler<LoginAccountCommand, LoginResponse>
{
    private readonly IAccountsRepository _accountsRepository;
    private readonly ISessionsRepository _sessionsRepository;
    private readonly ITransactionManager _transactionManager;
    private readonly IPasswordHasher<Account> _passwordHasher;
    private readonly IValidator<LoginAccountCommand> _validator;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<LoginAccountHandler> _logger;

    public LoginAccountHandler(
        IAccountsRepository accountsRepository,
        ISessionsRepository sessionsRepository,
        ITransactionManager transactionManager,
        IPasswordHasher<Account> passwordHasher,
        IValidator<LoginAccountCommand> validator,
        TimeProvider timeProvider,
        ILogger<LoginAccountHandler> logger)
    {
        _accountsRepository = accountsRepository;
        _sessionsRepository = sessionsRepository;
        _transactionManager = transactionManager;
        _passwordHasher = passwordHasher;
        _validator = validator;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<Result<LoginResponse, Error>> Handle(LoginAccountCommand command, CancellationToken cancellationToken)
    {
        var validationResult = await _validator.ValidateAsync(command, cancellationToken);
        if (!validationResult.IsValid)
        {
            return validationResult.ToError();
        }

        var login = Login.Create(command.Login).Value;
        var result = await _transactionManager.ExecuteAsync<LoginResponse>(async token =>
        {
            var account = await _accountsRepository.FindByLoginForUpdateAsync(login.Value, token);
            if (account is null || account.State != AccountState.Active)
            {
                return AccountErrors.InvalidCredentials();
            }

            var verification = _passwordHasher.VerifyHashedPassword(account, account.PasswordHash, command.Password!);
            if (verification == PasswordVerificationResult.Failed)
            {
                return AccountErrors.InvalidCredentials();
            }

            if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            {
                account.SetPasswordHash(_passwordHasher.HashPassword(account, command.Password!));
            }

            var sessionToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                .TrimEnd('=').Replace('+', '-').Replace('/', '_');

            var tokenHash = SHA256.HashData(Encoding.UTF8.GetBytes(sessionToken));

            var session = Session.Create(account.Id, tokenHash, _timeProvider.GetUtcNow().UtcDateTime);
            await _sessionsRepository.AddAsync(session, token);

            var saveResult = await _transactionManager.SaveChangesAsync(token);
            if (saveResult.IsFailure)
            {
                return saveResult.Error;
            }

            return new LoginResponse(
                sessionToken,
                session.ExpiresAt,
                new AccountDto(
                    account.Id,
                    account.Login.Value,
                    account.Name.FirstName,
                    account.Name.LastName,
                    account.Role.ToString(),
                    account.State.ToString())
                );
        }, cancellationToken);

        if (result.IsSuccess)
        {
            LogAccountSignedIn(result.Value.Account.Id);
        }

        return result;
    }

    [LoggerMessage(LogLevel.Information, "Account {AccountId} signed in")]
    private partial void LogAccountSignedIn(Guid accountId);
}
