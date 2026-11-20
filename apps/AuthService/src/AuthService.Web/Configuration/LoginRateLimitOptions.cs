namespace AuthService.Web.Configuration;

public record LoginRateLimitOptions
{
    public const string PolicyName = "login";
    public int PermitLimit { get; init; } = 10;
    public TimeSpan Window { get; init; } = TimeSpan.FromMinutes(1);
}
