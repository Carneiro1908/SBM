// Models/RefreshToken.cs
// Stores JWT refresh tokens (rolling refresh strategy).

namespace SBM.AuthApi.Models;

public class RefreshToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    // SHA-256 hash of the opaque token sent to the client; never persist the bearer value.
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public bool Revoked { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    public User User { get; set; } = null!;
}
