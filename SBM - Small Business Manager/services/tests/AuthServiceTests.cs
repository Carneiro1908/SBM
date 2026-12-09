using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SBM.AuthApi.DTOs.Auth;
using SBM.AuthApi.Models;
using SBM.AuthApi.Services;
using SBM.AuthApi.Settings;
using Xunit;

namespace SBM.ServiceTests;

public sealed class AuthServiceTests
{
    private const string Password = "Correct horse battery staple";

    [Fact]
    public async Task LoginWithAuthenticatorIssuesChallengeThenSetupAndVerificationConsumeIt()
    {
        await using var database = await AuthTestDatabase.CreateAsync();
        var user = new User
        {
            Email = "secure@example.test",
            FullName = "Secure User",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password, workFactor: 4),
            UseAuthenticator = true
        };
        database.Db.Users.Add(user);
        await database.Db.SaveChangesAsync();

        var service = CreateAuthService(database.Db);
        var challenge = await service.LoginAsync(new LoginRequest
        {
            AccountName = " secure user ",
            Password = Password
        });

        Assert.NotNull(challenge);
        Assert.True(challenge.RequiresAuthenticator);
        Assert.True(challenge.RequiresAuthenticatorSetup);
        Assert.Empty(challenge.AccessToken);
        Assert.Null(challenge.User);
        Assert.NotNull(challenge.ChallengeToken);

        var setup = await service.BeginAuthenticatorSetupAsync(challenge.ChallengeToken);
        Assert.NotNull(setup);
        Assert.Contains("otpauth://totp/SBM%3Asecure%40example.test", setup.OtpauthUri);
        Assert.Contains($"secret={setup.Secret}", setup.OtpauthUri);
        Assert.Null(await service.VerifyAuthenticatorAsync(challenge.ChallengeToken, "abc123"));

        var verified = await service.VerifyAuthenticatorAsync(
            challenge.ChallengeToken,
            GetCurrentTotpCode(setup.Secret));

        Assert.NotNull(verified);
        Assert.False(verified.RequiresAuthenticator);
        Assert.False(string.IsNullOrWhiteSpace(verified.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(verified.RefreshToken));
        Assert.True((await database.Db.Users.FindAsync(user.Id))!.AuthenticatorSecretProtected is not null);
        Assert.Null(await service.VerifyAuthenticatorAsync(
            challenge.ChallengeToken,
            GetCurrentTotpCode(setup.Secret)));
    }

    [Fact]
    public async Task RefreshRotatesTokenAndLogoutRevokesReplacement()
    {
        await using var database = await AuthTestDatabase.CreateAsync();
        var user = new User
        {
            Email = "member@example.test",
            FullName = "Member",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password, workFactor: 4)
        };
        database.Db.Users.Add(user);
        await database.Db.SaveChangesAsync();
        var service = CreateAuthService(database.Db);

        var login = await service.LoginAsync(new LoginRequest
        {
            AccountName = user.FullName,
            Password = Password
        });
        Assert.NotNull(login);
        Assert.False(login.RequiresAuthenticator);

        var rotated = await service.RefreshTokenAsync(login.RefreshToken);
        Assert.NotNull(rotated);
        Assert.NotEqual(login.RefreshToken, rotated.RefreshToken);
        Assert.Null(await service.RefreshTokenAsync(login.RefreshToken));

        Assert.True(await service.LogoutAsync(rotated.RefreshToken));
        Assert.Null(await service.RefreshTokenAsync(rotated.RefreshToken));
        Assert.False(await service.LogoutAsync("unknown-token"));
    }

    [Fact]
    public async Task LoginRejectsBadPasswordAndInactiveAccounts()
    {
        await using var database = await AuthTestDatabase.CreateAsync();
        var inactive = new User
        {
            Email = "inactive@example.test",
            FullName = "Inactive",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password, workFactor: 4),
            IsActive = false
        };
        database.Db.Users.Add(inactive);
        await database.Db.SaveChangesAsync();
        var service = CreateAuthService(database.Db);

        Assert.Null(await service.LoginAsync(new LoginRequest
        {
            AccountName = inactive.FullName,
            Password = Password
        }));
        Assert.Null(await service.LoginAsync(new LoginRequest
        {
            AccountName = inactive.FullName,
            Password = "incorrect"
        }));
    }

    [Fact]
    public async Task AccountTierBlocksNewBusinessesAndLinkedUsersAtTheConfiguredCaps()
    {
        await using var database = await AuthTestDatabase.CreateAsync();
        var owner = new User
        {
            Email = "owner@example.test",
            FullName = "Owner",
            PasswordHash = "hash",
            AccountTier = "basic"
        };
        var employees = Enumerable.Range(1, 3).Select(index => new User
        {
            Email = $"employee{index}@example.test",
            FullName = $"Employee {index}",
            PasswordHash = "hash"
        }).ToArray();
        var businessId = Guid.NewGuid();
        database.Db.Users.Add(owner);
        database.Db.Users.AddRange(employees);
        database.Db.UserBusinessAccesses.Add(new UserBusinessAccess
        {
            UserId = owner.Id,
            BusinessTypeId = 1,
            RoleId = 2,
            BusinessEntityId = businessId
        });
        await database.Db.SaveChangesAsync();

        var service = new UserService(database.Db);
        Assert.False(await service.GrantBusinessAccessAsync(
            owner.Id, 1, 2, Guid.NewGuid()));
        Assert.True(await service.GrantBusinessAccessAsync(
            employees[0].Id, 1, 3, businessId));
        Assert.True(await service.GrantBusinessAccessAsync(
            employees[1].Id, 1, 3, businessId));
        Assert.False(await service.GrantBusinessAccessAsync(
            employees[2].Id, 1, 3, businessId));
        Assert.Equal(3, Assert.Single(
            await service.GetAllUsersAsync(), user => user.Id == owner.Id).ActiveLinkedUsers);

        owner.AccountTier = "pro";
        await database.Db.SaveChangesAsync();
        Assert.True(await service.GrantBusinessAccessAsync(
            owner.Id, 1, 2, Guid.NewGuid()));
        Assert.True(await service.GrantBusinessAccessAsync(
            employees[2].Id, 1, 3, businessId));
    }

    [Fact]
    public async Task LastActivePlatformAdministratorCannotBeDisabledDemotedOrDeleted()
    {
        await using var database = await AuthTestDatabase.CreateAsync();
        var admin = new User
        {
            Email = "only-admin@example.test",
            FullName = "Only Admin",
            PasswordHash = "test-hash",
            IsPlatformAdmin = true,
            IsActive = true,
            UseAuthenticator = true
        };
        var actor = new User
        {
            Email = "actor@example.test",
            FullName = "Actor",
            PasswordHash = "test-hash"
        };
        database.Db.Users.AddRange(admin, actor);
        await database.Db.SaveChangesAsync();

        var service = new UserService(database.Db);
        var demote = await service.UpdateUserAsync(admin.Id, new AdminUserRequest(
            admin.Email, admin.FullName, null, null, true, false, true));
        var disable = await service.UpdateUserAsync(admin.Id, new AdminUserRequest(
            admin.Email, admin.FullName, null, null, false, true, true));
        var delete = await service.DeleteUserAsync(admin.Id, actor.Id);

        Assert.Equal(AdminUserUpdateResult.LastAdministrator, demote);
        Assert.Equal(AdminUserUpdateResult.LastAdministrator, disable);
        Assert.Equal(AdminUserDeleteResult.LastAdministrator, delete);
        var persistedAdmin = await database.Db.Users.SingleAsync(user => user.Id == admin.Id);
        Assert.True(persistedAdmin.IsActive);
        Assert.True(persistedAdmin.IsPlatformAdmin);
    }

    [Fact]
    public async Task AccountBootstrapReusesExistingEmailsIgnoringCase()
    {
        await using var database = await AuthTestDatabase.CreateAsync();
        var adminId = Guid.NewGuid();
        var testId = Guid.NewGuid();
        database.Db.Users.AddRange(
            new User
            {
                Id = adminId,
                Email = "ADMIN@example.test",
                FullName = "Existing Admin",
                PasswordHash = "existing-hash",
                IsPlatformAdmin = true
            },
            new User
            {
                Id = testId,
                Email = "TEST@example.test",
                FullName = "Existing Test",
                PasswordHash = "existing-hash"
            });
        await database.Db.SaveChangesAsync();

        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Bootstrap:Admin:Email"] = "admin@example.test",
                ["Bootstrap:Admin:FullName"] = "Admin",
                ["Bootstrap:Admin:Password"] = "AdminPassword!123456",
                ["Bootstrap:Admin:UserId"] = adminId.ToString(),
                ["Bootstrap:Test:Email"] = "test@example.test",
                ["Bootstrap:Test:FullName"] = "Test Account",
                ["Bootstrap:Test:Password"] = "TestPassword!123456",
                ["Bootstrap:Test:UserId"] = testId.ToString(),
                ["Bootstrap:Test:BusinessEntityId"] = Guid.NewGuid().ToString()
            }).Build();

        await new AccountBootstrapper(database.Db, configuration).EnsureInitialAccountsAsync();

        Assert.Equal(2, await database.Db.Users.CountAsync());
        Assert.Equal("admin@example.test", (await database.Db.Users.FindAsync(adminId))!.Email);
        Assert.Equal("test@example.test", (await database.Db.Users.FindAsync(testId))!.Email);
    }

    [Fact]
    public void AccessTokenContainsOnlyActiveBusinessAccessesAndAdminClaim()
    {
        var tokenService = CreateTokenService();
        var entityId = Guid.NewGuid();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = "admin@example.test",
            FullName = "Platform Admin",
            IsPlatformAdmin = true
        };
        var accesses = new[]
        {
            new UserBusinessAccess
            {
                IsActive = true,
                BusinessType = new BusinessType { Slug = "bakery" },
                Role = new Role { Name = "owner" },
                BusinessEntityId = entityId
            },
            new UserBusinessAccess
            {
                IsActive = false,
                BusinessType = new BusinessType { Slug = "salon" },
                Role = new Role { Name = "employee" }
            }
        };

        var token = tokenService.GenerateAccessToken(user, accesses);
        var principal = new JwtSecurityTokenHandler().ValidateToken(
            token,
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = "test-issuer",
                ValidateAudience = true,
                ValidAudience = "test-audience",
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSecret)),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            },
            out _);

        Assert.Contains(principal.Claims, claim =>
            claim.Type == "business_access" && claim.Value == $"bakery:owner:{entityId}");
        Assert.DoesNotContain(principal.Claims, claim => claim.Type == "business_access" && claim.Value.StartsWith("salon:"));
        Assert.Contains(principal.Claims, claim => claim.Type == "platform_admin" && claim.Value == "true");
        Assert.Equal(
            user.Id.ToString(),
            new JwtSecurityTokenHandler().ReadJwtToken(token).Claims
                .Single(claim => claim.Type == JwtRegisteredClaimNames.Sub).Value);
    }

    private static AuthService CreateAuthService(SBM.AuthApi.Data.AuthDbContext db)
        => new(db, CreateTokenService(), new EphemeralDataProtectionProvider(),
            new Microsoft.Extensions.Configuration.ConfigurationBuilder().Build());

    private static TokenService CreateTokenService()
        => new(Options.Create(new JwtSettings
        {
            SecretKey = TestSecret,
            Issuer = "test-issuer",
            Audience = "test-audience",
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        }));

    private const string TestSecret = "test-only-signing-key-which-is-longer-than-sixty-four-bytes-for-isolated-tests";

    private static string GetCurrentTotpCode(string secret)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var secretBytes = new List<byte>();
        var buffer = 0;
        var bitCount = 0;
        foreach (var character in secret)
        {
            buffer = (buffer << 5) | alphabet.IndexOf(character);
            bitCount += 5;
            if (bitCount < 8)
                continue;
            bitCount -= 8;
            secretBytes.Add((byte)(buffer >> bitCount));
        }

        var step = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        var counter = BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(step));
        var hash = HMACSHA1.HashData(secretBytes.ToArray(), counter);
        var offset = hash[^1] & 0x0f;
        var binary = ((hash[offset] & 0x7f) << 24) |
                     ((hash[offset + 1] & 0xff) << 16) |
                     ((hash[offset + 2] & 0xff) << 8) |
                     (hash[offset + 3] & 0xff);
        return (binary % 1_000_000).ToString("D6");
    }
}
