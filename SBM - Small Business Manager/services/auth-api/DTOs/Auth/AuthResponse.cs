// DTOs/Auth/AuthResponse.cs
// Returned after a successful login or token refresh.

namespace SBM.AuthApi.DTOs.Auth;

public class AuthResponse
{
    /// <summary>Short-lived JWT access token (15 minutes by default).</summary>
    public string AccessToken { get; set; } = string.Empty;

    /// <summary>Long-lived refresh token (7 days by default). Store in httpOnly cookie.</summary>
    public string RefreshToken { get; set; } = string.Empty;

    /// <summary>UTC timestamp when the access token expires.</summary>
    public DateTime AccessTokenExpires { get; set; }

    public bool RequiresAuthenticator { get; set; }
    public bool RequiresAuthenticatorSetup { get; set; }
    public string? ChallengeToken { get; set; }

    /// <summary>Basic user information to display in the UI.</summary>
    public UserInfo User { get; set; } = null!;
}

public class UserInfo
{
    public Guid Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public bool UseAuthenticator { get; set; }
    public bool IsPlatformAdmin { get; set; }

    /// <summary>List of business types this user has access to.</summary>
    public IEnumerable<BusinessAccessInfo> BusinessAccesses { get; set; } = [];
}

public class BusinessAccessInfo
{
    public string BusinessTypeSlug { get; set; } = string.Empty;
    public string BusinessTypeName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public Guid? BusinessEntityId { get; set; }
}
