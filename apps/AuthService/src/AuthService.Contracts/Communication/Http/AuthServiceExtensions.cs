using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace AuthService.Contracts.Communication.Http;

public static class AuthServiceExtensions
{
    public static IServiceCollection AddAuthService(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<AuthServiceOptions>()
            .Bind(configuration.GetSection(nameof(AuthServiceOptions)))
            .Validate(
                static options =>
                    options.BaseAddress is { IsAbsoluteUri: true, Scheme: "http" or "https" },
                $"{nameof(AuthServiceOptions)}:{nameof(AuthServiceOptions.BaseAddress)} must be an absolute HTTP(S) URL.")
            .Validate(
                static options =>
                    options.Timeout > TimeSpan.Zero
                    && options.Timeout <= TimeSpan.FromMilliseconds(int.MaxValue),
                $"{nameof(AuthServiceOptions)}:{nameof(AuthServiceOptions.Timeout)} must be positive and no greater than 2147483647 milliseconds")
            .ValidateOnStart();

        services.AddHttpClient<IAuthServiceCommunication, HttpCommunicationService>(
            (sp, config) =>
            {
                var authServiceOptions = sp.GetRequiredService<IOptions<AuthServiceOptions>>().Value;

                config.BaseAddress = new Uri(authServiceOptions.BaseAddress.AbsoluteUri.TrimEnd('/') + "/");
                config.Timeout = authServiceOptions.Timeout;
            }
        );

        return services;
    }
}
