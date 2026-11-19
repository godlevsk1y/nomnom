using System.Diagnostics.CodeAnalysis;

namespace AuthService.Contracts.Communication.Http;

public record AuthServiceOptions
{
    public required Uri BaseAddress { get; init; }
    public required TimeSpan Timeout { get; init; }

    public AuthServiceOptions() { }

    [SetsRequiredMembers]
    public AuthServiceOptions(Uri baseAddress, TimeSpan timeout)
    {
        BaseAddress = baseAddress;
        Timeout = timeout;
    }
}
