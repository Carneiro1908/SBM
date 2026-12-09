// Services/ITokenService.cs and TokenService.cs
// Responsible for generating and validating JWT access tokens and refresh tokens.

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SBM.AuthApi.Models;
using SBM.AuthApi.Settings;

namespace SBM.AuthApi.Services;

// ---------------------------------------------------------------------------
// Interface
// ---------------------------------------------------------------------------
public interface ITokenService
{
    /// <summary>Creates a signed JWT access token for the given user.</summary>
    string GenerateAccessToken(User user, IEnumerable<UserBusinessAccess> accesses);

    /// <summary>Creates a secure random refresh token string.</summary>
    string GenerateRefreshToken();

    /// <summary>Returns the expiry time for a new access token.</summary>
    DateTime GetAccessTokenExpiry();

    /// <summary>Returns the expiry time for a new refresh token.</summary>
    DateTime GetRefreshTokenExpiry();
}

// ---------------------------------------------------------------------------
// Implementation
// ---------------------------------------------------------------------------
public class TokenService(IOptions<JwtSettings> jwtOptions) : ITokenService
{
    private readonly JwtSettings _jwt = jwtOptions.Value;

    public string GenerateAccessToken(User user, IEnumerable<UserBusinessAccess> accesses)
    {
        // Build a list of claims to embed inside the token
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub,   user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(JwtRegisteredClaimNames.Name,  user.FullName),
            new(JwtRegisteredClaimNames.Jti,   Guid.NewGuid().ToString())  // unique token ID
        };

        // Include each business access as a claim so the frontend can read it directly
        foreach (var access in accesses.Where(a => a.IsActive))
        {
            claims.Add(new Claim(
                "business_access",
                $"{access.BusinessType?.Slug}:{access.Role?.Name}:{access.BusinessEntityId}"
            ));
        }

        if (user.IsPlatformAdmin)
            claims.Add(new Claim("platform_admin", "true"));

        var key         = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer:             _jwt.Issuer,
            audience:           _jwt.Audience,
            claims:             claims,
            notBefore:          DateTime.UtcNow,
            expires:            GetAccessTokenExpiry(),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string GenerateRefreshToken()
    {
        // Generate a 64-byte cryptographically secure random token
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(bytes);
    }

    public DateTime GetAccessTokenExpiry()
        => DateTime.UtcNow.AddMinutes(_jwt.AccessTokenMinutes);

    public DateTime GetRefreshTokenExpiry()
        => DateTime.UtcNow.AddDays(_jwt.RefreshTokenDays);
}
