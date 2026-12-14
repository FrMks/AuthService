using AuthService.Domain;

namespace AuthService.UnitTests;

public sealed class RefreshSessionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RevokePreservesFirstRevocation(bool rotated)
    {
        var session = new RefreshSession { TokenHash = new string('A', 64) };
        var revokedAt = DateTimeOffset.UtcNow;
        Guid? replacementId = rotated ? Guid.NewGuid() : null;

        session.Revoke(revokedAt, replacementId);
        session.Revoke(revokedAt.AddMinutes(1), Guid.NewGuid());

        Assert.Equal(revokedAt, session.RevokedAt);
        Assert.Equal(replacementId, session.ReplacedById);
    }
}
