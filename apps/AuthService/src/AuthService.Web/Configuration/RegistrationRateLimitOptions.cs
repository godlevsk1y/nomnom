namespace AuthService.Web.Configuration;

public record RegistrationRateLimitOptions
{
    public const string PolicyName = "registration";
    public int PermitLimit { get; init; } = 5;
    public TimeSpan Window { get; init; } = TimeSpan.FromMinutes(1);
}
