using AuthService.Contracts.Communication.Http;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AuthService.Contracts.Authentication;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddAuthServiceAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddAuthService(configuration);

        services
            .AddAuthentication(RemoteSessionAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, RemoteSessionAuthenticationHandler>(
                RemoteSessionAuthenticationHandler.SchemeName,
                _ => {}
            );

        services.AddAuthorization();

        return services;
    }
}