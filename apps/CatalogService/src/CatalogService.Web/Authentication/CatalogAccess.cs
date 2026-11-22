using AuthService.Contracts.Sessions;

namespace CatalogService.Web.Authentication;

internal static class CatalogAccess
{
    internal const string ManageProducts = "ManageProducts";

    internal static Guid GetAccountId(HttpContext context) =>
        context.Features.Get<SessionResponse>()!.AccountId;
}
