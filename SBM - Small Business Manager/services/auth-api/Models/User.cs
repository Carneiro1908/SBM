// Models/User.cs
// Entity representing a platform user stored in the auth database.

namespace SBM.AuthApi.Models;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? AvatarUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsEmailVerified { get; set; } = false;
    public bool IsPlatformAdmin { get; set; }
    public string AccountTier { get; set; } = "basic";
    public bool UseAuthenticator { get; set; }
    public string? AuthenticatorSecretProtected { get; set; }
    public string? PendingAuthenticatorSecretProtected { get; set; }
    public string? AuthenticatorChallengeHash { get; set; }
    public DateTime? AuthenticatorChallengeExpiresAt { get; set; }
    public string? EmailVerifyToken { get; set; }
    public string? ResetToken { get; set; }
    public DateTime? ResetTokenExpires { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DeletionScheduledAt { get; set; }
    public string BillingPlan { get; set; } = "monthly";
    public DateTime? BillingStartDate { get; set; }

    // Navigation properties
    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
    public ICollection<UserBusinessAccess> BusinessAccesses { get; set; } = [];
    public ICollection<BillingPayment> BillingPayments { get; set; } = [];
}
