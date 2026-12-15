namespace AuthService.Domain;

public sealed class RefreshSession
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public Guid FamilyId { get; init; }
    public required string TokenHash { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset? RevokedAt { get; private set; }
    public Guid? ReplacedById { get; private set; }

    public void Revoke(DateTimeOffset revokedAt, Guid? replacedById = null)
    {
        // Повторный отзыв сохраняет исходное время и ссылку на результат ротации.
        if (RevokedAt.HasValue)
            return;

        RevokedAt = revokedAt;
        ReplacedById = replacedById;
    }
}
