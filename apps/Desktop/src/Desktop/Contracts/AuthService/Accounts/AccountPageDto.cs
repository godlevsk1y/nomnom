namespace AuthService.Contracts.Accounts;

public sealed record AccountPageDto(IReadOnlyList<AccountDto> Items, int Page, int PageSize, long TotalCount);
