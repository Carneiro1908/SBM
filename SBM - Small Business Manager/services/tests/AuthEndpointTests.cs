using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Encodings.Web;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using FluentValidation;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SBM.AuthApi.DTOs.Auth;
using SBM.AuthApi.Endpoints;
using SBM.AuthApi.Services;
using Xunit;

namespace SBM.ServiceTests;

public sealed class AuthEndpointTests
{
    [Fact]
    public async Task InvalidLoginIsRejectedAndRefreshRequiresCookieWhileLogoutClearsIt()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddRateLimiter(options =>
            options.AddFixedWindowLimiter("auth_limiter", limiter =>
            {
                limiter.PermitLimit = 20;
                limiter.Window = TimeSpan.FromMinutes(1);
                limiter.QueueLimit = 0;
            }));
        builder.Services.AddSingleton<IValidator<LoginRequest>, LoginRequestValidator>();
        builder.Services.AddSingleton<IValidator<RegisterRequest>, RegisterRequestValidator>();
        builder.Services.AddSingleton<IValidator<AuthenticatorChallengeRequest>, AuthenticatorChallengeRequestValidator>();
        builder.Services.AddSingleton<IValidator<AuthenticatorVerifyRequest>, AuthenticatorVerifyRequestValidator>();
        builder.Services.AddSingleton<IAuthService>(new FakeAuthService());

        await using var app = builder.Build();
        app.UseRateLimiter();
        app.MapAuthEndpoints();
        await app.StartAsync();
        var client = app.GetTestClient();

        var invalidLogin = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest { AccountName = " ", Password = string.Empty });
        Assert.Equal(HttpStatusCode.BadRequest, invalidLogin.StatusCode);

        var invalidSetup = await client.PostAsJsonAsync(
            "/api/auth/authenticator/setup",
            new AuthenticatorChallengeRequest(" "));
        Assert.Equal(HttpStatusCode.BadRequest, invalidSetup.StatusCode);

        var invalidVerification = await client.PostAsJsonAsync(
            "/api/auth/authenticator/verify",
            new AuthenticatorVerifyRequest("challenge-token", "12ab"));
        Assert.Equal(HttpStatusCode.BadRequest, invalidVerification.StatusCode);

        var refreshWithoutCookie = await client.PostAsync("/api/auth/refresh", content: null);
        Assert.Equal(HttpStatusCode.Unauthorized, refreshWithoutCookie.StatusCode);

        var logout = await client.PostAsync("/api/auth/logout", content: null);
        Assert.Equal(HttpStatusCode.OK, logout.StatusCode);
        Assert.Contains(logout.Headers.GetValues("Set-Cookie"),
            cookie => cookie.StartsWith("sbm_refresh=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AuthenticatorChallengeDoesNotSetRefreshCookieAndVerificationUsesHttpOnlyCookie()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddRateLimiter(options =>
            options.AddFixedWindowLimiter("auth_limiter", limiter =>
            {
                limiter.PermitLimit = 20;
                limiter.Window = TimeSpan.FromMinutes(1);
                limiter.QueueLimit = 0;
            }));
        builder.Services.AddSingleton<IValidator<LoginRequest>, LoginRequestValidator>();
        builder.Services.AddSingleton<IValidator<RegisterRequest>, RegisterRequestValidator>();
        builder.Services.AddSingleton<IValidator<AuthenticatorChallengeRequest>, AuthenticatorChallengeRequestValidator>();
        builder.Services.AddSingleton<IValidator<AuthenticatorVerifyRequest>, AuthenticatorVerifyRequestValidator>();
        builder.Services.AddSingleton<IAuthService>(new FakeAuthService());

        await using var app = builder.Build();
        app.UseRateLimiter();
        app.MapAuthEndpoints();
        await app.StartAsync();

        var client = app.GetTestClient();
        var challengeResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest { AccountName = "Auth User", Password = "password" });

        Assert.Equal(HttpStatusCode.OK, challengeResponse.StatusCode);
        Assert.False(challengeResponse.Headers.Contains("Set-Cookie"));
        using var challengeBody = JsonDocument.Parse(await challengeResponse.Content.ReadAsStringAsync());
        Assert.True(challengeBody.RootElement.GetProperty("requiresAuthenticator").GetBoolean());
        Assert.Equal("challenge-token", challengeBody.RootElement.GetProperty("challengeToken").GetString());

        var verifyResponse = await client.PostAsJsonAsync(
            "/api/auth/authenticator/verify",
            new AuthenticatorVerifyRequest("challenge-token", "123456"));

        Assert.Equal(HttpStatusCode.OK, verifyResponse.StatusCode);
        var cookie = Assert.Single(verifyResponse.Headers.GetValues("Set-Cookie"));
        Assert.Contains("sbm_refresh=secret-refresh-token", cookie);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        using var verifyBody = JsonDocument.Parse(await verifyResponse.Content.ReadAsStringAsync());
        Assert.Equal(string.Empty, verifyBody.RootElement.GetProperty("refreshToken").GetString());
        Assert.DoesNotContain("secret-refresh-token", verifyBody.RootElement.GetRawText());
    }

    [Fact]
    public async Task AdminAccountListRequiresAdminAndReturnsFrontendContract()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthentication("test")
            .AddScheme<AuthenticationSchemeOptions, AdminTestHandler>("test", _ => { });
        builder.Services.AddAuthorization(options =>
            options.AddPolicy("admin", policy => policy.RequireClaim("platform_admin", "true")));
        builder.Services.AddSingleton<IUserService>(new FakeUserService());

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapUserEndpoints();
        await app.StartAsync();

        var client = app.GetTestClient();
        using var forbiddenResponse = await client.GetAsync("/api/admin/users");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenResponse.StatusCode);

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/admin/users");
        request.Headers.Add("X-Test-Admin", "true");
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var account = Assert.Single(body.RootElement.EnumerateArray());
        Assert.Equal("admin@example.test", account.GetProperty("email").GetString());
        Assert.Equal("business", account.GetProperty("accountTier").GetString());
        Assert.Equal(2, account.GetProperty("activeLinkedUsers").GetInt32());
        var access = Assert.Single(account.GetProperty("businessAccesses").EnumerateArray());
        Assert.Equal("bakery", access.GetProperty("businessTypeSlug").GetString());
        Assert.Equal("owner", access.GetProperty("role").GetString());
    }

    [Fact]
    public async Task AdminAccountMutationsRejectInvalidPayloadsWithValidationProblemDetails()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthentication("test")
            .AddScheme<AuthenticationSchemeOptions, AdminTestHandler>("test", _ => { });
        builder.Services.AddAuthorization(options =>
            options.AddPolicy("admin", policy => policy.RequireClaim("platform_admin", "true")));
        builder.Services.AddSingleton<IUserService>(new FakeUserService());

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapUserEndpoints();
        await app.StartAsync();

        var client = app.GetTestClient();
        using var invalidCreate = new HttpRequestMessage(HttpMethod.Post, "/api/admin/users")
        {
            Content = JsonContent.Create(new AdminUserRequest(
                "not-an-email", " ", null, "short", true, false, false, "unknown"))
        };
        invalidCreate.Headers.Add("X-Test-Admin", "true");
        using var createResponse = await client.SendAsync(invalidCreate);

        Assert.Equal(HttpStatusCode.BadRequest, createResponse.StatusCode);
        Assert.Contains("application/problem+json", createResponse.Content.Headers.ContentType?.MediaType);
        using var createBody = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var createErrors = createBody.RootElement.GetProperty("errors");
        Assert.True(createErrors.TryGetProperty("email", out _));
        Assert.True(createErrors.TryGetProperty("fullName", out _));
        Assert.True(createErrors.TryGetProperty("password", out _));
        Assert.True(createErrors.TryGetProperty("accountTier", out _));

        using var invalidTier = new HttpRequestMessage(
            HttpMethod.Put,
            $"/api/admin/users/{Guid.NewGuid()}/tier")
        {
            Content = JsonContent.Create(new UpdateAccountTierRequest("unknown"))
        };
        invalidTier.Headers.Add("X-Test-Admin", "true");
        using var tierResponse = await client.SendAsync(invalidTier);

        Assert.Equal(HttpStatusCode.BadRequest, tierResponse.StatusCode);
        Assert.Contains("application/problem+json", tierResponse.Content.Headers.ContentType?.MediaType);
        using var tierBody = JsonDocument.Parse(await tierResponse.Content.ReadAsStringAsync());
        Assert.True(tierBody.RootElement.GetProperty("errors").TryGetProperty("tier", out _));
    }

    private sealed class AdminTestHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new List<Claim> { new("sub", Guid.NewGuid().ToString()) };
            if (Request.Headers.ContainsKey("X-Test-Admin"))
                claims.Add(new Claim("platform_admin", "true"));
            var identity = new ClaimsIdentity(claims, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class FakeUserService : IUserService
    {
        public Task<IReadOnlyList<AdminUserInfo>> GetAllUsersAsync(CancellationToken ct = default)
            => Task.FromResult<IReadOnlyList<AdminUserInfo>>(
            [new AdminUserInfo(
                Guid.NewGuid(), "admin@example.test", "Platform Admin", null, true, true, true,
                "business", 2, DateTime.UtcNow,
                null,
                [new BusinessAccessInfo
                {
                    BusinessTypeSlug = "bakery",
                    BusinessTypeName = "Bakery",
                    Role = "owner",
                    BusinessEntityId = Guid.NewGuid()
                }])]);

        public Task<UserInfo?> GetByIdAsync(Guid id, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<AdminUserInfo?> CreateUserAsync(AdminUserRequest request, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<AdminUserUpdateResult> UpdateUserAsync(Guid id, AdminUserRequest request, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<bool> SetAccountTierAsync(Guid id, string tier, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<bool> IsAccountTierSupportedAsync(string tier, CancellationToken ct = default)
            => Task.FromResult(tier is "basic" or "pro" or "business");
        public Task<IReadOnlyList<SBM.AuthApi.Models.AccountTierDefinition>> GetAccountTierDefinitionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<SBM.AuthApi.Models.AccountTierDefinition>>([]);
        public Task<bool> SaveAccountTierDefinitionAsync(SBM.AuthApi.Models.AccountTierDefinition definition, bool create, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> DeleteAccountTierDefinitionAsync(string code, CancellationToken ct = default) => Task.FromResult(true);
        public Task<AdminUserDeleteResult> DeleteUserAsync(Guid id, Guid actorId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<bool> GrantBusinessAccessAsync(Guid userId, int businessTypeId, int roleId, Guid? entityId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<bool> RevokeBusinessAccessAsync(Guid userId, int businessTypeId, Guid? entityId, CancellationToken ct = default) => throw new NotImplementedException();
        public Task<bool> SetUseAuthenticatorAsync(Guid userId, bool useAuthenticator, CancellationToken ct = default) => throw new NotImplementedException();
    }

    private sealed class FakeAuthService : IAuthService
    {
        public Task<AuthResponse?> LoginAsync(LoginRequest request, CancellationToken ct = default)
            => Task.FromResult<AuthResponse?>(new AuthResponse
            {
                RequiresAuthenticator = true,
                RequiresAuthenticatorSetup = true,
                ChallengeToken = "challenge-token"
            });

        public Task<AuthResponse?> LoginWithMarketingLinkAsync(
            string token, CancellationToken ct = default)
            => Task.FromResult<AuthResponse?>(null);

        public Task<AuthResponse?> RefreshTokenAsync(string refreshToken, CancellationToken ct = default)
            => Task.FromResult<AuthResponse?>(null);

        public Task<bool> LogoutAsync(string refreshToken, CancellationToken ct = default)
            => Task.FromResult(true);

        public Task<AuthResponse?> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
            => Task.FromResult<AuthResponse?>(null);

        public Task<AuthenticatorSetupResponse?> BeginAuthenticatorSetupAsync(
            string challengeToken, CancellationToken ct = default)
            => Task.FromResult<AuthenticatorSetupResponse?>(null);

        public Task<AuthResponse?> VerifyAuthenticatorAsync(
            string challengeToken, string code, CancellationToken ct = default)
            => Task.FromResult<AuthResponse?>(new AuthResponse
            {
                AccessToken = "access-token",
                RefreshToken = "secret-refresh-token",
                AccessTokenExpires = DateTime.UtcNow.AddMinutes(15),
                User = new UserInfo
                {
                    Id = Guid.NewGuid(),
                    Email = "auth@example.test",
                    FullName = "Authenticator User"
                }
            });
    }
}
