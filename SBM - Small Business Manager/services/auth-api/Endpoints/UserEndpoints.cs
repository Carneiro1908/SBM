// Endpoints/UserEndpoints.cs
// Maps user profile and business access management endpoints.

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using SBM.AuthApi.Data;
using SBM.AuthApi.Models;
using SBM.AuthApi.Services;

namespace SBM.AuthApi.Endpoints;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this WebApplication app)
    {
        app.MapGet("/api/admin/business-types", async ([Microsoft.AspNetCore.Mvc.FromServices] AuthDbContext db, CancellationToken ct) =>
            Results.Ok(await db.BusinessTypes.AsNoTracking()
                .OrderBy(type => type.Name)
                .Select(type => new { type.Id, type.Slug, type.Name, type.IsActive })
                .ToListAsync(ct)))
            .WithTags("Platform administration")
            .RequireAuthorization("admin")
            .WithSummary("List active business types for platform administration.");

        var group = app.MapGroup("/api/users")
                       .WithTags("Users")
                       .RequireAuthorization();

        // GET /api/users/me
        // Returns the profile of the currently authenticated user
        group.MapGet("/me", async (
            ClaimsPrincipal principal,
            IUserService userService,
            CancellationToken ct) =>
        {
            var userId = GetUserId(principal);
            if (userId == Guid.Empty) return Results.Unauthorized();

            var user = await userService.GetByIdAsync(userId, ct);
            return user is null ? Results.NotFound() : Results.Ok(user);
        })
        .WithSummary("Get the profile of the currently authenticated user.");

        // POST /api/users/{userId}/access
        // Admin-only: grant a user access to a business type
        group.MapPost("/{userId:guid}/access", async (
            Guid userId,
            GrantAccessRequest request,
            IUserService userService,
            CancellationToken ct) =>
        {
            var success = await userService.GrantBusinessAccessAsync(
                userId, request.BusinessTypeId, request.RoleId, request.BusinessEntityId, ct);

            return success
                ? Results.Ok()
                : Results.Conflict("The access could not be granted. Check the account, business type, role, and account tier limits.");
        })
        .WithSummary("Grant a user access to a business type (admin only).")
        .RequireAuthorization("admin");

        // DELETE /api/users/{userId}/access/{businessTypeId}
        // Admin-only: revoke a user's access to a business type
        group.MapDelete("/{userId:guid}/access/{businessTypeId:int}", async (
            Guid userId,
            int businessTypeId,
            Guid? entityId,
            IUserService userService,
            CancellationToken ct) =>
        {
            var success = await userService.RevokeBusinessAccessAsync(userId, businessTypeId, entityId, ct);
            return success ? Results.Ok() : Results.NotFound();
        })
        .WithSummary("Revoke a user's access to a business type (admin only).")
        .RequireAuthorization("admin");

        // PUT /api/users/{userId}/use-authenticator
        group.MapPut("/{userId:guid}/use-authenticator", async (
            Guid userId,
            SetUseAuthenticatorRequest request,
            IUserService userService,
            CancellationToken ct) =>
        {
            var account = await userService.GetByIdAsync(userId, ct);
            if (account is null)
                return Results.NotFound();
            if (account.IsPlatformAdmin && !request.UseAuthenticator)
                return Results.Conflict("Platform administrator accounts must keep Google Authenticator enabled.");

            var success = await userService.SetUseAuthenticatorAsync(
                userId, request.UseAuthenticator, ct);
            return success ? Results.Ok() : Results.Conflict();
        })
        .WithSummary("Enable or disable Google Authenticator for a user (admin only).")
        .RequireAuthorization("admin");

        var adminUsers = app.MapGroup("/api/admin/users")
            .WithTags("Platform administration")
            .RequireAuthorization("admin");

        adminUsers.MapGet("/", async (IUserService userService, CancellationToken ct) =>
            Results.Ok(await userService.GetAllUsersAsync(ct)))
            .WithSummary("List platform accounts (admin only).");

        adminUsers.MapPut("/{userId:guid}/tier", async (
            Guid userId,
            UpdateAccountTierRequest request,
            IUserService userService,
            CancellationToken ct) =>
        {
            if (!await userService.IsAccountTierSupportedAsync(request.Tier, ct))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["tier"] = ["Choose a tier from the configured catalog."]
                });

            return await userService.SetAccountTierAsync(userId, request.Tier, ct)
                ? Results.NoContent()
                : Results.NotFound();
        })
        .WithSummary("Assign an account tier (admin only).");

        adminUsers.MapPost("/", async (
            AdminUserRequest request,
            IUserService userService,
            CancellationToken ct) =>
        {
            var invalid = ValidateAdminUserRequest(request, creating: true);
            if (request.AccountTier is not null &&
                !await userService.IsAccountTierSupportedAsync(request.AccountTier, ct))
            {
                invalid ??= new Dictionary<string, string[]>();
                invalid["accountTier"] = ["Choose a tier from the configured catalog."];
            }
            if (invalid is not null)
                return Results.ValidationProblem(invalid);

            var created = await userService.CreateUserAsync(request, ct);
            return created is null
                ? Results.Problem("An account with this email already exists.", statusCode: 409)
                : Results.Created($"/api/admin/users/{created.Id}", created);
        })
        .WithSummary("Create a platform account (admin only).");

        adminUsers.MapPut("/{userId:guid}", async (
            Guid userId,
            AdminUserRequest request,
            IUserService userService,
            CancellationToken ct) =>
        {
            var invalid = ValidateAdminUserRequest(request, creating: false);
            if (request.AccountTier is not null &&
                !await userService.IsAccountTierSupportedAsync(request.AccountTier, ct))
            {
                invalid ??= new Dictionary<string, string[]>();
                invalid["accountTier"] = ["Choose a tier from the configured catalog."];
            }
            if (invalid is not null)
                return Results.ValidationProblem(invalid);

            var result = await userService.UpdateUserAsync(userId, request, ct);
            return result switch
            {
                AdminUserUpdateResult.Success => Results.NoContent(),
                AdminUserUpdateResult.NotFound => Results.NotFound(),
                AdminUserUpdateResult.EmailConflict =>
                    Results.Problem("An account with this email already exists.", statusCode: 409),
                AdminUserUpdateResult.LastAdministrator =>
                    Results.Problem("The last active platform administrator cannot be disabled or demoted.", statusCode: 409),
                _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
            };
        })
        .WithSummary("Update account details, status, administrator flag, and password (admin only).");

        adminUsers.MapDelete("/{userId:guid}", async (
            Guid userId,
            ClaimsPrincipal principal,
            IUserService userService,
            CancellationToken ct) =>
        {
            var actorId = GetUserId(principal);
            if (actorId == Guid.Empty)
                return Results.Unauthorized();

            var result = await userService.DeleteUserAsync(userId, actorId, ct);
            return result switch
            {
                AdminUserDeleteResult.Success => Results.NoContent(),
                AdminUserDeleteResult.NotFound => Results.NotFound(),
                AdminUserDeleteResult.CannotDeleteSelf =>
                    Results.Problem("You cannot delete your own account.", statusCode: 409),
                AdminUserDeleteResult.LastAdministrator =>
                    Results.Problem("The last active platform administrator cannot be deleted.", statusCode: 409),
                _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
            };
        })
        .WithSummary("Schedule account deletion after a 14-day recovery period (admin only).");
    }

    // ---------------------------------------------------------------------------
    // Private helpers
    // ---------------------------------------------------------------------------

    private static Guid GetUserId(ClaimsPrincipal principal)
    {
        var sub = principal.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(sub, out var id) ? id : Guid.Empty;
    }

    private static Dictionary<string, string[]>? ValidateAdminUserRequest(
        AdminUserRequest request, bool creating)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.Email) || request.Email.Length > 255 ||
            !System.Net.Mail.MailAddress.TryCreate(request.Email.Trim(), out var parsedEmail) ||
            !string.Equals(parsedEmail.Address, request.Email.Trim(), StringComparison.OrdinalIgnoreCase))
            errors["email"] = ["A valid email address of at most 255 characters is required."];

        if (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Trim().Length > 255)
            errors["fullName"] = ["A full name of at most 255 characters is required."];

        if (!string.IsNullOrEmpty(request.Phone) && request.Phone.Length > 30)
            errors["phone"] = ["Phone must be at most 30 characters."];

        if (creating && !IsStrongPassword(request.Password))
            errors["password"] = ["Password must be at least 12 characters and include uppercase, lowercase, numeric, and special characters."];
        else if (!string.IsNullOrEmpty(request.Password) && !IsStrongPassword(request.Password))
            errors["password"] = ["Password must be at least 12 characters and include uppercase, lowercase, numeric, and special characters."];

        if (request.IsPlatformAdmin && !request.UseAuthenticator)
            errors["useAuthenticator"] = ["Platform administrator accounts must require Google Authenticator."];

        return errors.Count == 0 ? null : errors;
    }

    private static bool IsStrongPassword(string? password)
        => password is { Length: >= 12 } &&
           password.Any(char.IsUpper) &&
           password.Any(char.IsLower) &&
           password.Any(char.IsDigit) &&
           password.Any(character => !char.IsLetterOrDigit(character));
}


// Request body for granting access
public record GrantAccessRequest(int BusinessTypeId, int RoleId, Guid? BusinessEntityId);
public record SetUseAuthenticatorRequest(bool UseAuthenticator);
