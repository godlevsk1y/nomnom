namespace AuthService.Domain.Models;

public class Session
{
    public Guid Id { get; private set; }
    public Guid AccountId { get; private set; }
    public byte[] TokenHash { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }

    private Session() { } // EF Core

    public static Session Create(Guid accountId, byte[] tokenHash, DateTime createdAt) => new()
    {
        Id = Guid.NewGuid(),
        AccountId = accountId,
        TokenHash = tokenHash,
        CreatedAt = createdAt,
        ExpiresAt = createdAt.AddHours(720),
    };
}
