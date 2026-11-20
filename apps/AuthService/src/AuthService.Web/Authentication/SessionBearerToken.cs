using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace AuthService.Web.Authentication;

internal static class SessionBearerToken
{
    internal static byte[]? ReadHash(HttpRequest request)
    {
        if (request.Headers.Authorization.Count != 1 ||
            !AuthenticationHeaderValue.TryParse(request.Headers.Authorization.ToString(), out var header) ||
            !string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase) ||
            header.Parameter is not { Length: 43 } token ||
            !token.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_'))
        {
            return null;
        }

        return SHA256.HashData(Encoding.UTF8.GetBytes(token));
    }
}
