// Services/AuthService.cs
// Handles login, registration, and token refresh logic.

using System.Security.Cryptography;
using System.Globalization;
using System.Text;
using System.Data;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using SBM.AuthApi.Data;
using SBM.AuthApi.DTOs.Auth;
using SBM.AuthApi.Models;

namespace SBM.AuthApi.Services;

// ---------------------------------------------------------------------------
// Interface
// ---------------------------------------------------------------------------
public interface IAuthService
{
    Task<AuthResponse?> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<AuthResponse?> LoginWithMarketingLinkAsync(string token, CancellationToken ct = default);
    Task<AuthResponse?> RefreshTokenAsync(string refreshToken, CancellationToken ct = default);
    Task<bool> LogoutAsync(string refreshToken, CancellationToken ct = default);
    Task<AuthResponse?> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<AuthenticatorSetupResponse?> BeginAuthenticatorSetupAsync(string challengeToken, CancellationToken ct = default);
    Task<AuthResponse?> VerifyAuthenticatorAsync(string challengeToken, string code, CancellationToken ct = default);
}

// ---------------------------------------------------------------------------
// Implementation
// ---------------------------------------------------------------------------
public class AuthService(
    AuthDbContext db,
    ITokenService tokenService,
    IDataProtectionProvider dataProtectionProvider,
    IConfiguration configuration) : IAuthService
{
    private readonly IDataProtector _authenticatorProtector =
        dataProtectionProvider.CreateProtector("SBM.Authenticator.Totp.v1");

    public async Task<AuthResponse?> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        // Accept either the account's email or its existing account name (full name).
        var accountName = request.AccountName.Trim();
        var normalizedAccountName = accountName.ToLower();
        var user = await db.Users
            .Include(u => u.BusinessAccesses)
                .ThenInclude(a => a.BusinessType)
            .Include(u => u.BusinessAccesses)
                .ThenInclude(a => a.Role)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedAccountName, ct)
            ?? await db.Users
                .Include(u => u.BusinessAccesses)
                    .ThenInclude(a => a.BusinessType)
                .Include(u => u.BusinessAccesses)
                    .ThenInclude(a => a.Role)
                .FirstOrDefaultAsync(u => u.FullName.ToLower() == normalizedAccountName, ct);

        // Verify user exists, is active, and password matches
        if (user is null || !user.IsActive)
            return null;

        if (!BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            return null;

        if (user.UseAuthenticator)
        {
            var challengeToken = CreateChallengeToken();
            user.AuthenticatorChallengeHash = HashChallengeToken(challengeToken);
            user.AuthenticatorChallengeExpiresAt = DateTime.UtcNow.AddMinutes(5);
            await db.SaveChangesAsync(ct);

            return new AuthResponse
            {
                RequiresAuthenticator = true,
                RequiresAuthenticatorSetup = user.AuthenticatorSecretProtected is null,
                ChallengeToken = challengeToken
            };
        }

        return await IssueTokensAsync(user, ct);
    }

    public async Task<AuthResponse?> LoginWithMarketingLinkAsync(
        string token, CancellationToken ct = default)
    {
        var configuredToken = configuration["MarketingAccess:Token"];
        var email = configuration["MarketingAccess:Email"]?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(configuredToken) || configuredToken.Length < 32 ||
            string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(token) || token.Length > 512)
            return null;

        var expected = SHA256.HashData(Encoding.UTF8.GetBytes(configuredToken));
        var supplied = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        if (!CryptographicOperations.FixedTimeEquals(expected, supplied))
            return null;

        var user = await db.Users
            .Include(account => account.BusinessAccesses).ThenInclude(access => access.BusinessType)
            .Include(account => account.BusinessAccesses).ThenInclude(access => access.Role)
            .FirstOrDefaultAsync(account => account.Email.ToLower() == email &&
                account.IsActive && !account.IsPlatformAdmin && !account.UseAuthenticator, ct);
        return user is null ? null : await IssueTokensAsync(user, ct);
    }

    public async Task<AuthResponse?> RefreshTokenAsync(string refreshToken, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        // Find a valid (non-revoked, non-expired) refresh token
        var tokenRecord = await db.RefreshTokens
            .Include(t => t.User)
                .ThenInclude(u => u.BusinessAccesses)
                    .ThenInclude(a => a.BusinessType)
            .Include(t => t.User)
                .ThenInclude(u => u.BusinessAccesses)
                    .ThenInclude(a => a.Role)
            .FirstOrDefaultAsync(t =>
                t.TokenHash == HashRefreshToken(refreshToken) &&
                !t.Revoked &&
                t.ExpiresAt > DateTime.UtcNow,
                ct);

        if (tokenRecord is null || !tokenRecord.User.IsActive)
            return null;

        if (tokenRecord.User.UseAuthenticator && tokenRecord.User.AuthenticatorSecretProtected is null)
            return null;

        // Claim the old token atomically. Two overlapping refresh requests must
        // not both issue a new session from the same refresh token.
        var claimed = await db.RefreshTokens
            .Where(token => token.Id == tokenRecord.Id && !token.Revoked && token.ExpiresAt > DateTime.UtcNow)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.Revoked, true), ct);
        if (claimed != 1)
            return null;

        var user = await db.Users
            .Include(account => account.BusinessAccesses).ThenInclude(access => access.BusinessType)
            .Include(account => account.BusinessAccesses).ThenInclude(access => access.Role)
            .FirstOrDefaultAsync(account => account.Id == tokenRecord.UserId && account.IsActive, ct);
        if (user is null || (user.UseAuthenticator && user.AuthenticatorSecretProtected is null))
            return null;

        var response = await IssueTokensAsync(user, ct);
        await transaction.CommitAsync(ct);
        return response;
    }

    public async Task<bool> LogoutAsync(string refreshToken, CancellationToken ct = default)
    {
        var changed = await db.RefreshTokens
            .Where(token => token.TokenHash == HashRefreshToken(refreshToken) && !token.Revoked)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.Revoked, true), ct);
        return changed == 1;
    }

    public async Task<AuthResponse?> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(user => user.Email.ToLower() == email, ct))
            return null;

        var user = new User
        {
            Email        = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password, workFactor: 12),
            FullName     = request.FullName.Trim(),
            Phone        = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
            UseAuthenticator = false
        };

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
            var response = await IssueTokensAsync(user, ct);
            await transaction.CommitAsync(ct);
            return response;
        }
        catch (DbUpdateException exception) when (IsEmailConstraintViolation(exception))
        {
            db.Entry(user).State = EntityState.Detached;
            return null;
        }
    }

    public async Task<AuthenticatorSetupResponse?> BeginAuthenticatorSetupAsync(
        string challengeToken, CancellationToken ct = default)
    {
        var user = await FindValidChallengeUserAsync(challengeToken, ct);
        if (user is null || !user.UseAuthenticator || user.AuthenticatorSecretProtected is not null)
            return null;

        if (user.PendingAuthenticatorSecretProtected is null)
        {
            var protectedSecret = _authenticatorProtector.Protect(Totp.GenerateSecret());
            var challengeHash = HashChallengeToken(challengeToken);
            var now = DateTime.UtcNow;
            await db.Users
                .Where(account => account.Id == user.Id && account.UseAuthenticator &&
                    account.AuthenticatorSecretProtected == null &&
                    account.PendingAuthenticatorSecretProtected == null &&
                    account.AuthenticatorChallengeHash == challengeHash &&
                    account.AuthenticatorChallengeExpiresAt > now)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(account => account.PendingAuthenticatorSecretProtected, protectedSecret), ct);
        }

        // Use the persisted value so concurrent setup requests return the same
        // QR secret, rather than one caller receiving a secret that lost a race.
        var persistedSecret = await db.Users.AsNoTracking()
            .Where(account => account.Id == user.Id && account.UseAuthenticator &&
                account.AuthenticatorSecretProtected == null &&
                account.AuthenticatorChallengeHash == HashChallengeToken(challengeToken) &&
                account.AuthenticatorChallengeExpiresAt > DateTime.UtcNow)
            .Select(account => account.PendingAuthenticatorSecretProtected)
            .FirstOrDefaultAsync(ct);
        if (persistedSecret is null)
            return null;

        var pendingSecret = _authenticatorProtector.Unprotect(persistedSecret);
        var label = Uri.EscapeDataString($"SBM:{user.Email}");
        var issuer = Uri.EscapeDataString("SBM");
        var uri = $"otpauth://totp/{label}?secret={pendingSecret}&issuer={issuer}&digits=6&period=30";

        return new AuthenticatorSetupResponse(pendingSecret, uri);
    }

    public async Task<AuthResponse?> VerifyAuthenticatorAsync(
        string challengeToken, string code, CancellationToken ct = default)
    {
        var user = await FindValidChallengeUserAsync(challengeToken, ct);
        if (user is null || !user.UseAuthenticator)
            return null;

        // BeginAuthenticatorSetupAsync stores the pending secret with
        // ExecuteUpdateAsync, which bypasses EF Core's change tracker. This
        // challenge may already have a tracked User instance with a null
        // PendingAuthenticatorSecretProtected value, so reload before choosing
        // the secret to verify.
        await db.Entry(user).ReloadAsync(ct);
        if (!user.IsActive || !user.UseAuthenticator)
            return null;

        var isSetup = user.AuthenticatorSecretProtected is null;
        var protectedSecret = isSetup
            ? user.PendingAuthenticatorSecretProtected
            : user.AuthenticatorSecretProtected;
        if (protectedSecret is null)
            return null;

        var secret = _authenticatorProtector.Unprotect(protectedSecret);
        if (!Totp.Verify(secret, code, DateTimeOffset.UtcNow))
            return null;

        var challengeHash = HashChallengeToken(challengeToken);
        var now = DateTime.UtcNow;
        var challengeClaim = db.Users.Where(u =>
            u.Id == user.Id &&
            u.AuthenticatorChallengeHash == challengeHash &&
            u.AuthenticatorChallengeExpiresAt > now &&
            u.IsActive &&
            u.UseAuthenticator);

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var claimed = isSetup
            ? await challengeClaim.ExecuteUpdateAsync(setters => setters
                .SetProperty(u => u.AuthenticatorSecretProtected, user.PendingAuthenticatorSecretProtected)
                .SetProperty(u => u.PendingAuthenticatorSecretProtected, (string?)null)
                .SetProperty(u => u.AuthenticatorChallengeHash, (string?)null)
                .SetProperty(u => u.AuthenticatorChallengeExpiresAt, (DateTime?)null), ct)
            : await challengeClaim.ExecuteUpdateAsync(setters => setters
                .SetProperty(u => u.AuthenticatorChallengeHash, (string?)null)
                .SetProperty(u => u.AuthenticatorChallengeExpiresAt, (DateTime?)null), ct);

        if (claimed != 1)
            return null;

        if (isSetup)
        {
            user.AuthenticatorSecretProtected = user.PendingAuthenticatorSecretProtected;
            user.PendingAuthenticatorSecretProtected = null;
        }
        user.AuthenticatorChallengeHash = null;
        user.AuthenticatorChallengeExpiresAt = null;

        var response = await IssueTokensAsync(user, ct);
        await transaction.CommitAsync(ct);
        return response;
    }

    // ---------------------------------------------------------------------------
    // Private helpers
    // ---------------------------------------------------------------------------

    /// <summary>
    /// Creates a new access token + refresh token pair, persists the refresh token,
    /// and returns the full AuthResponse DTO.
    /// </summary>
    private async Task<AuthResponse> IssueTokensAsync(User user, CancellationToken ct)
    {
        var accesses      = user.BusinessAccesses.ToList();
        var accessToken   = tokenService.GenerateAccessToken(user, accesses);
        var refreshToken  = tokenService.GenerateRefreshToken();

        // Persist the new refresh token
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId    = user.Id,
            TokenHash = HashRefreshToken(refreshToken),
            ExpiresAt = tokenService.GetRefreshTokenExpiry()
        });
        await db.SaveChangesAsync(ct);

        return new AuthResponse
        {
            AccessToken        = accessToken,
            RefreshToken       = refreshToken,
            AccessTokenExpires = tokenService.GetAccessTokenExpiry(),
            User = new UserInfo
            {
                Id         = user.Id,
                Email      = user.Email,
                FullName   = user.FullName,
                AvatarUrl  = user.AvatarUrl,
                UseAuthenticator = user.UseAuthenticator,
                IsPlatformAdmin = user.IsPlatformAdmin,
                BusinessAccesses = accesses
                    .Where(a => a.IsActive)
                    .Select(a => new BusinessAccessInfo
                    {
                        BusinessTypeSlug = a.BusinessType?.Slug ?? string.Empty,
                        BusinessTypeName = a.BusinessType?.Name ?? string.Empty,
                        Role             = a.Role?.Name ?? string.Empty,
                        BusinessEntityId = a.BusinessEntityId
                    })
            }
        };
    }

    private async Task<User?> FindValidChallengeUserAsync(string challengeToken, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(challengeToken))
            return null;

        var challengeHash = HashChallengeToken(challengeToken);
        return await db.Users
            .Include(u => u.BusinessAccesses)
                .ThenInclude(a => a.BusinessType)
            .Include(u => u.BusinessAccesses)
                .ThenInclude(a => a.Role)
            .FirstOrDefaultAsync(u =>
                u.AuthenticatorChallengeHash == challengeHash &&
                u.AuthenticatorChallengeExpiresAt > DateTime.UtcNow &&
                u.IsActive && u.UseAuthenticator, ct);
    }

    private static string CreateChallengeToken()
        => Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    private static string HashChallengeToken(string token)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    internal static string HashRefreshToken(string token)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static bool IsEmailConstraintViolation(DbUpdateException exception)
    {
        if (exception.InnerException is Npgsql.PostgresException
            {
                SqlState: Npgsql.PostgresErrorCodes.UniqueViolation,
                ConstraintName: { } constraintName
            })
            return constraintName.Contains("email", StringComparison.OrdinalIgnoreCase);

        return exception.InnerException?.Message.Contains(
            "users.email", StringComparison.OrdinalIgnoreCase) == true;
    }
}

public sealed record AuthenticatorSetupResponse(string Secret, string OtpauthUri);

internal static class Totp
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static string GenerateSecret()
    {
        var bytes = RandomNumberGenerator.GetBytes(20);
        var result = new StringBuilder((bytes.Length * 8 + 4) / 5);
        var buffer = 0;
        var bitsInBuffer = 0;

        foreach (var value in bytes)
        {
            buffer = (buffer << 8) | value;
            bitsInBuffer += 8;
            while (bitsInBuffer >= 5)
            {
                bitsInBuffer -= 5;
                result.Append(Base32Alphabet[(buffer >> bitsInBuffer) & 31]);
            }
        }

        if (bitsInBuffer > 0)
            result.Append(Base32Alphabet[(buffer << (5 - bitsInBuffer)) & 31]);

        return result.ToString();
    }

    public static bool Verify(string secret, string code, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(code) || code.Length != 6 ||
            code.Any(character => character is < '0' or > '9'))
            return false;

        var secretBytes = DecodeBase32(secret);
        var currentStep = (now.ToUnixTimeSeconds() / 30);
        var suppliedCode = Encoding.ASCII.GetBytes(code);

        for (var offset = -1; offset <= 1; offset++)
        {
            var expectedCode = Encoding.ASCII.GetBytes(GenerateCode(secretBytes, currentStep + offset));
            if (CryptographicOperations.FixedTimeEquals(suppliedCode, expectedCode))
                return true;
        }

        return false;
    }

    private static string GenerateCode(byte[] secret, long timeStep)
    {
        var counter = BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(timeStep));
        var hash = HMACSHA1.HashData(secret, counter);
        var offset = hash[^1] & 0x0f;
        var binary =
            ((hash[offset] & 0x7f) << 24) |
            ((hash[offset + 1] & 0xff) << 16) |
            ((hash[offset + 2] & 0xff) << 8) |
            (hash[offset + 3] & 0xff);

        return (binary % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
    }

    private static byte[] DecodeBase32(string value)
    {
        var output = new List<byte>(value.Length * 5 / 8);
        var buffer = 0;
        var bitsInBuffer = 0;

        foreach (var character in value)
        {
            var digit = Base32Alphabet.IndexOf(char.ToUpperInvariant(character));
            if (digit < 0)
                throw new FormatException("The stored authenticator secret is not valid Base32.");

            buffer = (buffer << 5) | digit;
            bitsInBuffer += 5;
            if (bitsInBuffer >= 8)
            {
                bitsInBuffer -= 8;
                output.Add((byte)(buffer >> bitsInBuffer));
            }
        }

        return output.ToArray();
    }
}
