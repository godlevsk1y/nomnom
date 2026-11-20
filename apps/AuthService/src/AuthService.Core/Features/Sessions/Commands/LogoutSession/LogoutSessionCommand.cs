using Godleback.Shared.Core.Abstractions;

namespace AuthService.Core.Features.Sessions.Commands.LogoutSession;

public record LogoutSessionCommand(byte[] TokenHash) : ICommand;
