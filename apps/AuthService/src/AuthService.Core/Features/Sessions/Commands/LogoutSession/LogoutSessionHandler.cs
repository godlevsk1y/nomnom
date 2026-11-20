using AuthService.Contracts.Sessions;
using CSharpFunctionalExtensions;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Core.Database;
using Godleback.Shared.Kernel.Errors;

namespace AuthService.Core.Features.Sessions.Commands.LogoutSession;

public class LogoutSessionHandler(ISessionsRepository sessionsRepository, ITransactionManager transactionManager)
    : ICommandHandler<LogoutSessionCommand, LogoutResponse>
{
    public Task<Result<LogoutResponse, Error>> Handle(LogoutSessionCommand command, CancellationToken cancellationToken) =>
        transactionManager.ExecuteAsync<LogoutResponse>(async token =>
        {
            await sessionsRepository.DeleteByTokenHashAsync(command.TokenHash, token);
            return new LogoutResponse(true);
        }, cancellationToken);
}
