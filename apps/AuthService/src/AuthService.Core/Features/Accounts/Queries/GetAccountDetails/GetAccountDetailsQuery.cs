using Godleback.Shared.Core.Abstractions;

namespace AuthService.Core.Features.Accounts.Queries.GetAccountDetails;

public sealed record GetAccountDetailsQuery(Guid AccountId) : IQuery;
