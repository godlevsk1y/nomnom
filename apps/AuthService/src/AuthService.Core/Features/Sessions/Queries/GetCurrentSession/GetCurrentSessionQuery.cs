using Godleback.Shared.Core.Abstractions;

namespace AuthService.Core.Features.Sessions.Queries.GetCurrentSession;

public record GetCurrentSessionQuery(byte[] TokenHash) : IQuery;
