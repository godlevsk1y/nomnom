using Godleback.Shared.Core.Abstractions;

namespace AuthService.Core.Features.Accounts.Queries.ListAccounts;

public sealed record ListAccountsQuery(int Page, int PageSize, string? Search, string? Role) : IQuery;
