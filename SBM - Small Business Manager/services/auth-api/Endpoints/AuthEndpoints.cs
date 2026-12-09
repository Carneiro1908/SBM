// Endpoints/AuthEndpoints.cs
// Maps the authentication-related HTTP endpoints (Minimal API style).

using FluentValidation;
using SBM.AuthApi.DTOs.Auth;
using SBM.AuthApi.Services;

namespace SBM.AuthApi.Endpoints;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auth")
                       .WithTags("Authentication")
                       .RequireRateLimiting("auth_limiter");

        // POST /api/auth/login
        group.MapPost("/login", async (
            LoginRequest request,
            IValidator<LoginRequest> validator,
            IAuthService authService,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            // Validate the incoming request body
            var validation = await validator.ValidateAsync(request, ct);
            if (!validation.IsValid)
                return Results.ValidationProblem(validation.ToDictionary());

            var result = await authService.LoginAsync(request, ct);
            if (result is null)
                return Results.Problem("Invalid account name or password.", statusCode: 401);

            if (result.RequiresAuthenticator)
                return Results.Ok(result);

            SetRefreshTokenCookie(ctx, result.RefreshToken);
            // Do not include the refresh token in the response body
            result.RefreshToken = string.Empty;
            return Results.Ok(result);
        })
        .WithSummary("Authenticate a user and receive a JWT access token.")
        .AllowAnonymous();

        group.MapPost("/authenticator/setup", async (
            AuthenticatorChallengeRequest request,
            IValidator<AuthenticatorChallengeRequest> validator,
            IAuthService authService,
            CancellationToken ct) =>
        {
            var validation = await validator.ValidateAsync(request, ct);
            if (!validation.IsValid)
                return Results.ValidationProblem(validation.ToDictionary());

            var result = await authService.BeginAuthenticatorSetupAsync(request.ChallengeToken, ct);
            return result is null
                ? Results.Unauthorized()
                : Results.Ok(result);
        })
        .WithSummary("Begin Google Authenticator setup for an authenticated account challenge.")
        .AllowAnonymous();

        group.MapPost("/authenticator/verify", async (
            AuthenticatorVerifyRequest request,
            IValidator<AuthenticatorVerifyRequest> validator,
            IAuthService authService,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var validation = await validator.ValidateAsync(request, ct);
            if (!validation.IsValid)
                return Results.ValidationProblem(validation.ToDictionary());

            var result = await authService.VerifyAuthenticatorAsync(
                request.ChallengeToken, request.Code, ct);
            if (result is null)
                return Results.Problem("Invalid or expired authenticator challenge or code.", statusCode: 401);

            SetRefreshTokenCookie(ctx, result.RefreshToken);
            result.RefreshToken = string.Empty;
            return Results.Ok(result);
        })
        .WithSummary("Verify a Google Authenticator code and complete login or enrollment.")
        .AllowAnonymous();

        group.MapPost("/register", () => Results.Problem(
            "Public account registration is disabled.",
            statusCode: StatusCodes.Status410Gone))
        .WithSummary("Public account registration is disabled.")
        .AllowAnonymous();

        group.MapPost("/marketing-access", async (
            MarketingAccessRequest request,
            IAuthService authService,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            var result = await authService.LoginWithMarketingLinkAsync(request.Token, ct);
            if (result is null)
                return Results.Problem("The access link is invalid or unavailable.", statusCode: 401);

            SetRefreshTokenCookie(ctx, result.RefreshToken);
            result.RefreshToken = string.Empty;
            return Results.Ok(result);
        })
        .WithSummary("Start a session for the configured marketing account using its private link.")
        .AllowAnonymous();

        // POST /api/auth/refresh
        group.MapPost("/refresh", async (
            IAuthService authService,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            // Read the refresh token from the httpOnly cookie
            if (!ctx.Request.Cookies.TryGetValue("sbm_refresh", out var refreshToken))
                return Results.Problem("Refresh token not found.", statusCode: 401);

            var result = await authService.RefreshTokenAsync(refreshToken, ct);
            if (result is null)
                return Results.Problem("Invalid or expired refresh token.", statusCode: 401);

            SetRefreshTokenCookie(ctx, result.RefreshToken);
            result.RefreshToken = string.Empty;
            return Results.Ok(result);
        })
        .WithSummary("Exchange a refresh token for a new access token.")
        .AllowAnonymous();

        // POST /api/auth/logout
        group.MapPost("/logout", async (
            IAuthService authService,
            HttpContext ctx,
            CancellationToken ct) =>
        {
            if (ctx.Request.Cookies.TryGetValue("sbm_refresh", out var refreshToken))
            {
                await authService.LogoutAsync(refreshToken, ct);
            }

            // Clear the cookie on the client side
            ctx.Response.Cookies.Delete("sbm_refresh");
            return Results.Ok(new { message = "Logged out successfully." });
        })
        .WithSummary("Revoke the refresh token and clear the cookie.")
        .AllowAnonymous();
    }

    // ---------------------------------------------------------------------------
    // Private helpers
    // ---------------------------------------------------------------------------

    private static void SetRefreshTokenCookie(HttpContext ctx, string token)
    {
        ctx.Response.Cookies.Append("sbm_refresh", token, new CookieOptions
        {
            HttpOnly  = true,    // JavaScript cannot read this cookie
            Secure    = true,    // Only sent over HTTPS
            SameSite  = SameSiteMode.Strict,
            Expires   = DateTimeOffset.UtcNow.AddDays(7)
        });
    }
}

public sealed record AuthenticatorChallengeRequest(string ChallengeToken);
public sealed record AuthenticatorVerifyRequest(string ChallengeToken, string Code);
public sealed record MarketingAccessRequest(string Token);

public sealed class AuthenticatorChallengeRequestValidator
    : AbstractValidator<AuthenticatorChallengeRequest>
{
    public AuthenticatorChallengeRequestValidator()
    {
        RuleFor(request => request.ChallengeToken)
            .NotEmpty()
            .MaximumLength(256);
    }
}

public sealed class AuthenticatorVerifyRequestValidator
    : AbstractValidator<AuthenticatorVerifyRequest>
{
    public AuthenticatorVerifyRequestValidator()
    {
        RuleFor(request => request.ChallengeToken)
            .NotEmpty()
            .MaximumLength(256);
        RuleFor(request => request.Code)
            .NotEmpty()
            .Matches("^[0-9]{6}$");
    }
}
