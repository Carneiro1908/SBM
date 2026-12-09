// Settings/JwtSettings.cs
// Strongly-typed configuration model for JWT options (bound from appsettings.json).

namespace SBM.AuthApi.Settings;

public class JwtSettings
{
    /// <summary>The signing secret key. Must be at least 32 characters long.</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>Token issuer (typically the API URL).</summary>
    public string Issuer { get; set; } = string.Empty;

    /// <summary>Token audience (typically the frontend URL).</summary>
    public string Audience { get; set; } = string.Empty;

    /// <summary>Access token lifetime in minutes.</summary>
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>Refresh token lifetime in days.</summary>
    public int RefreshTokenDays { get; set; } = 7;
}
