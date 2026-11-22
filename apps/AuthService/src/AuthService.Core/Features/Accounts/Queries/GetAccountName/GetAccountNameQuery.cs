using Godleback.Shared.Core.Abstractions;

namespace AuthService.Core.Features.Accounts.Queries.GetAccountName;

public sealed record GetAccountNameQuery(Guid AccountId) : IQuery;
