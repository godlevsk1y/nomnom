using System.Globalization;
using System.Threading.RateLimiting;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;
using Microsoft.Extensions.Options;

namespace AuthService.Web.Configuration;

public static class RegistrationRateLimitExtensions
{
    public static IServiceCollection AddRegistrationRateLimit(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RegistrationRateLimitOptions>()
            .Bind(configuration.GetSection(nameof(RegistrationRateLimitOptions)))
            .Validate(options => options.PermitLimit > 0, "Registration permit limit must be positive.")
            .Validate(options => options.Window > TimeSpan.Zero, "Registration window must be positive.")
            .ValidateOnStart();
        services.AddRateLimiter();
        services.AddOptions<Microsoft.AspNetCore.RateLimiting.RateLimiterOptions>()
            .Configure<IOptions<RegistrationRateLimitOptions>>((options, settings) =>
            {
                var limit = settings.Value;
                options.AddPolicy(RegistrationRateLimitOptions.PolicyName, context =>
                    RateLimitPartition.GetFixedWindowLimiter(
                        context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = limit.PermitLimit,
                            Window = limit.Window,
                            QueueLimit = 0,
                            AutoReplenishment = true,
                        }));
                options.OnRejected = async (context, cancellationToken) =>
                {
                    var delay = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                        ? retryAfter : limit.Window;
                    var seconds = Math.Max(1, (long)Math.Ceiling(delay.TotalSeconds));
                    context.HttpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                    var error = Error.TooManyRequests(new ErrorMessage("account.registration.rate_limit",
                        $"Слишком много запросов регистрации. Повторите запрос через {seconds} секунд."));
                    await EndpointResults.Error(error).ExecuteAsync(context.HttpContext);
                };
            });
        return services;
    }
}
