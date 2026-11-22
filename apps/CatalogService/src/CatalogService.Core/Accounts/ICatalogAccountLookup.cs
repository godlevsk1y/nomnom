using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Core.Accounts;

public interface ICatalogAccountLookup
{
    Task<Result<AccountName, Error>> GetAsync(Guid accountId, CancellationToken cancellationToken);
}

public sealed record AccountName(Guid Id, string State, string? DisplayName);
