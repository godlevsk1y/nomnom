using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;

namespace AuthService.Contracts.Authentication;

internal static class SessionBearerToken
{
    private static readonly SearchValues<char> Base64UrlChars =
        SearchValues.Create("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_");

    internal static string? ReadToken(HttpRequest request)
    {
        if (request.Headers.Authorization.Count != 1)
        {
            return null;
        }

        var rawHeader = request.Headers.Authorization[0];
        if (!AuthenticationHeaderValue.TryParse(rawHeader, out var header))
        {
            return null;
        }

        if (!string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = header.Parameter;
        if (!IsValidTokenFormat(token))
        {
            return null;
        }

        return token;
    }

    private static bool IsValidTokenFormat([NotNullWhen(true)] string? token)
    {
        const int expectedLength = 43;
        return token is { Length: expectedLength } &&
               !token.AsSpan().ContainsAnyExcept(Base64UrlChars);
    }

}
