using System.Globalization;
using System.Threading.RateLimiting;
using Godleback.Shared.Framework.Results;
using Godleback.Shared.Kernel.Errors;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace AuthService.Web.Configuration;

public static class LoginRateLimitExtensions
{
    public static IServiceCollection AddLoginRateLimit(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<LoginRateLimitOptions>()
            .Bind(configuration.GetSection(nameof(LoginRateLimitOptions)))
            .Validate(options => options.PermitLimit > 0, "Login permit limit must be positive.")
            .Validate(options => options.Window > TimeSpan.Zero, "Login window must be positive.")
            .ValidateOnStart();
        services.AddRateLimiter(options =>
            options.AddPolicy<string, LoginRateLimitPolicy>(LoginRateLimitOptions.PolicyName));
        return services;
    }
}

internal sealed class LoginRateLimitPolicy(IOptions<LoginRateLimitOptions> settings) : IRateLimiterPolicy<string>
{
    public RateLimitPartition<string> GetPartition(HttpContext context) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.MapToIPv6().ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = settings.Value.PermitLimit,
                Window = settings.Value.Window,
                QueueLimit = 0,
                AutoReplenishment = true,
            });

    public Func<OnRejectedContext, CancellationToken, ValueTask>? OnRejected => async (context, cancellationToken) =>
    {
        var delay = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? retryAfter : settings.Value.Window;
        var seconds = Math.Max(1, (long)Math.Ceiling(delay.TotalSeconds));
        context.HttpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        var error = Error.TooManyRequests(new ErrorMessage("account.login.rate_limit",
            $"Слишком много запросов входа. Повторите запрос через {seconds} секунд."));
        await EndpointResults.Error(error).ExecuteAsync(context.HttpContext);
    };
}
