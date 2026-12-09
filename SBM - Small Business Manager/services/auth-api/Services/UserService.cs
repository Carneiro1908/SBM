// Services/UserService.cs
// Handles user profile queries and updates.

using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Data;
using SBM.AuthApi.Data;
using SBM.AuthApi.DTOs.Auth;

namespace SBM.AuthApi.Services;

public interface IUserService
{
    Task<UserInfo?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<AdminUserInfo>> GetAllUsersAsync(CancellationToken ct = default);
    Task<AdminUserInfo?> CreateUserAsync(AdminUserRequest request, CancellationToken ct = default);
    Task<AdminUserUpdateResult> UpdateUserAsync(Guid id, AdminUserRequest request, CancellationToken ct = default);
    Task<bool> SetAccountTierAsync(Guid id, string tier, CancellationToken ct = default);
    Task<bool> IsAccountTierSupportedAsync(string tier, CancellationToken ct = default);
    Task<IReadOnlyList<Models.AccountTierDefinition>> GetAccountTierDefinitionsAsync(CancellationToken ct = default);
    Task<bool> SaveAccountTierDefinitionAsync(Models.AccountTierDefinition definition, bool create, CancellationToken ct = default);
    Task<bool> DeleteAccountTierDefinitionAsync(string code, CancellationToken ct = default);
    Task<AdminUserDeleteResult> DeleteUserAsync(Guid id, Guid actorId, CancellationToken ct = default);
    Task<bool> GrantBusinessAccessAsync(Guid userId, int businessTypeId, int roleId, Guid? entityId, CancellationToken ct = default);
    Task<bool> RevokeBusinessAccessAsync(Guid userId, int businessTypeId, Guid? entityId, CancellationToken ct = default);
    Task<bool> SetUseAuthenticatorAsync(Guid userId, bool useAuthenticator, CancellationToken ct = default);
}

public class UserService(AuthDbContext db) : IUserService
{
    public async Task<bool> IsAccountTierSupportedAsync(string tier, CancellationToken ct = default)
        => await db.AccountTierDefinitions.AnyAsync(item => item.Code == tier, ct);

    public async Task<IReadOnlyList<Models.AccountTierDefinition>> GetAccountTierDefinitionsAsync(
        CancellationToken ct = default)
        => await db.AccountTierDefinitions.AsNoTracking().OrderBy(item => item.Name).ToListAsync(ct);

    public async Task<bool> SaveAccountTierDefinitionAsync(
        Models.AccountTierDefinition definition, bool create, CancellationToken ct = default)
    {
        var existing = await db.AccountTierDefinitions.FirstOrDefaultAsync(item => item.Code == definition.Code, ct);
        if (create && existing is not null || !create && existing is null)
            return false;
        if (existing is null)
        {
            existing = new Models.AccountTierDefinition { Code = definition.Code };
            db.AccountTierDefinitions.Add(existing);
        }
        existing.Name = definition.Name.Trim();
        existing.Classification = definition.Classification;
        existing.BusinessLimit = definition.BusinessLimit;
        existing.UserLimit = definition.UserLimit;
        existing.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAccountTierDefinitionAsync(string code, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(user => user.AccountTier == code, ct))
            return false;
        var definition = await db.AccountTierDefinitions.FirstOrDefaultAsync(item => item.Code == code, ct);
        if (definition is null)
            return false;
        db.AccountTierDefinitions.Remove(definition);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<UserInfo?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var user = await db.Users
            .Include(u => u.BusinessAccesses)
                .ThenInclude(a => a.BusinessType)
            .Include(u => u.BusinessAccesses)
                .ThenInclude(a => a.Role)
            .FirstOrDefaultAsync(u => u.Id == id && u.IsActive, ct);

        if (user is null) return null;

        return new UserInfo
        {
            Id        = user.Id,
            Email     = user.Email,
            FullName  = user.FullName,
            AvatarUrl = user.AvatarUrl,
            UseAuthenticator = user.UseAuthenticator,
            IsPlatformAdmin = user.IsPlatformAdmin,
            BusinessAccesses = user.BusinessAccesses
                .Where(a => a.IsActive)
                .Select(a => new BusinessAccessInfo
                {
                    BusinessTypeSlug = a.BusinessType?.Slug ?? string.Empty,
                    BusinessTypeName = a.BusinessType?.Name ?? string.Empty,
                    Role             = a.Role?.Name ?? string.Empty,
                    BusinessEntityId = a.BusinessEntityId
                })
        };
    }

    public async Task<IReadOnlyList<AdminUserInfo>> GetAllUsersAsync(CancellationToken ct = default)
    {
        var users = await db.Users
            .AsNoTracking()
            .Include(user => user.BusinessAccesses)
                .ThenInclude(access => access.BusinessType)
            .Include(user => user.BusinessAccesses)
                .ThenInclude(access => access.Role)
            .OrderBy(user => user.Email)
            .ToListAsync(ct);

        var ownerBusinessIds = users.ToDictionary(
            user => user.Id,
            user => user.IsActive
                ? user.BusinessAccesses
                    .Where(access => access.IsActive && access.Role?.Name == "owner")
                    .Where(access => access.BusinessEntityId.HasValue)
                    .Select(access => access.BusinessEntityId!.Value)
                    .ToHashSet()
                : new HashSet<Guid>());

        var activeUsersByBusiness = users
            .Where(user => user.IsActive)
            .SelectMany(user => user.BusinessAccesses
                .Where(access => access.IsActive && access.BusinessEntityId.HasValue)
                .Select(access => (BusinessId: access.BusinessEntityId!.Value, UserId: user.Id)))
            .GroupBy(link => link.BusinessId)
            .ToDictionary(
                group => group.Key,
                group => group.Select(link => link.UserId).ToHashSet());

        return users.Select(user =>
        {
            var ownedIds = ownerBusinessIds[user.Id];
            var linkedUserIds = new HashSet<Guid>();
            foreach (var businessId in ownedIds)
            {
                if (activeUsersByBusiness.TryGetValue(businessId, out var businessUsers))
                    linkedUserIds.UnionWith(businessUsers);
            }
            return ToAdminUserInfo(user, linkedUserIds.Count);
        }).ToList();
    }

    public async Task<AdminUserInfo?> CreateUserAsync(
        AdminUserRequest request, CancellationToken ct = default)
    {
        if (request.AccountTier is not null &&
            !await IsAccountTierSupportedAsync(request.AccountTier, ct))
            return null;
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(user => user.Email == email, ct))
            return null;

        var user = new Models.User
        {
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password!, workFactor: 12),
            FullName = request.FullName.Trim(),
            Phone = request.Phone,
            IsActive = request.IsActive,
            IsPlatformAdmin = request.IsPlatformAdmin,
            AccountTier = request.AccountTier ?? "basic",
            UseAuthenticator = request.UseAuthenticator,
            IsEmailVerified = true
        };

        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (IsEmailConstraintViolation(exception))
        {
            db.Entry(user).State = EntityState.Detached;
            return null;
        }
        return ToAdminUserInfo(user);
    }

    public async Task<AdminUserUpdateResult> UpdateUserAsync(
        Guid id, AdminUserRequest request, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, ct);
        var user = await db.Users
            .Include(account => account.BusinessAccesses)
                .ThenInclude(access => access.BusinessType)
            .Include(account => account.BusinessAccesses)
                .ThenInclude(access => access.Role)
            .FirstOrDefaultAsync(account => account.Id == id, ct);
        if (user is null)
            return AdminUserUpdateResult.NotFound;

        if (request.AccountTier is not null &&
            !await IsAccountTierSupportedAsync(request.AccountTier, ct))
            return AdminUserUpdateResult.InvalidAccountTier;

        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(account => account.Id != id && account.Email == email, ct))
            return AdminUserUpdateResult.EmailConflict;

        if (user.IsPlatformAdmin && (!request.IsPlatformAdmin || !request.IsActive) &&
            await db.Users.CountAsync(account => account.IsPlatformAdmin && account.IsActive, ct) <= 1)
            return AdminUserUpdateResult.LastAdministrator;

        user.Email = email;
        user.FullName = request.FullName.Trim();
        user.Phone = request.Phone;
        user.IsActive = request.IsActive;
        if (request.IsActive)
            user.DeletionScheduledAt = null;
        user.IsPlatformAdmin = request.IsPlatformAdmin;
        if (request.AccountTier is not null)
            user.AccountTier = request.AccountTier;
        user.UseAuthenticator = request.UseAuthenticator;
        if (!string.IsNullOrWhiteSpace(request.Password))
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password, workFactor: 12);

        user.AuthenticatorChallengeHash = null;
        user.AuthenticatorChallengeExpiresAt = null;
        user.UpdatedAt = DateTime.UtcNow;

        await db.RefreshTokens
            .Where(token => token.UserId == id && !token.Revoked)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.Revoked, true), ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException exception) when (IsEmailConstraintViolation(exception))
        {
            return AdminUserUpdateResult.EmailConflict;
        }
        await transaction.CommitAsync(ct);
        return AdminUserUpdateResult.Success;
    }

    public async Task<bool> SetAccountTierAsync(
        Guid id, string tier, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        if (!await IsAccountTierSupportedAsync(tier, ct))
            return false;
        var user = await db.Users.FirstOrDefaultAsync(account => account.Id == id, ct);
        if (user is null)
            return false;
        if (user.AccountTier == tier)
            return true;

        user.AccountTier = tier;
        user.UpdatedAt = DateTime.UtcNow;
        await db.RefreshTokens
            .Where(token => token.UserId == id && !token.Revoked)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.Revoked, true), ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<AdminUserDeleteResult> DeleteUserAsync(
        Guid id, Guid actorId, CancellationToken ct = default)
    {
        if (id == actorId)
            return AdminUserDeleteResult.CannotDeleteSelf;

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, ct);
        var user = await db.Users.FirstOrDefaultAsync(account => account.Id == id, ct);
        if (user is null)
            return AdminUserDeleteResult.NotFound;

        if (user.IsPlatformAdmin && user.IsActive &&
            await db.Users.CountAsync(account => account.IsPlatformAdmin && account.IsActive, ct) <= 1)
            return AdminUserDeleteResult.LastAdministrator;

        if (user.DeletionScheduledAt is not null)
            return AdminUserDeleteResult.Success;

        user.IsActive = false;
        user.DeletionScheduledAt = DateTime.UtcNow.AddDays(14);
        user.UpdatedAt = DateTime.UtcNow;
        user.ResetToken = null;
        user.ResetTokenExpires = null;
        user.EmailVerifyToken = null;
        user.AuthenticatorChallengeHash = null;
        user.AuthenticatorChallengeExpiresAt = null;
        user.PendingAuthenticatorSecretProtected = null;
        foreach (var access in await db.UserBusinessAccesses.Where(access => access.UserId == id).ToListAsync(ct))
            access.IsActive = false;
        await db.RefreshTokens
            .Where(token => token.UserId == id && !token.Revoked)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.Revoked, true), ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return AdminUserDeleteResult.Success;
    }

    public async Task<bool> GrantBusinessAccessAsync(
        Guid userId, int businessTypeId, int roleId, Guid? entityId, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var ownerRoleId = await db.Roles
            .Where(role => role.Name == "owner")
            .Select(role => (int?)role.Id)
            .FirstOrDefaultAsync(ct);
        var targetRole = await db.Roles.FirstOrDefaultAsync(role => role.Id == roleId, ct);
        var account = await db.Users.FirstOrDefaultAsync(user => user.Id == userId, ct);
        if (targetRole is null || account is null || !account.IsActive ||
            (targetRole.Name == "owner" && ownerRoleId is null))
            return false;
        if (!await db.BusinessTypes.AnyAsync(type => type.Id == businessTypeId && type.IsActive, ct))
            return false;

        var tier = await db.AccountTierDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Code == account.AccountTier, ct);
        if (tier is not null && targetRole.Name == "owner" && entityId is not null)
        {
            var alreadyOwnsBusiness = await db.UserBusinessAccesses.AnyAsync(access =>
                access.UserId == userId && access.BusinessTypeId == businessTypeId &&
                access.RoleId == ownerRoleId && access.BusinessEntityId == entityId && access.IsActive, ct);
            var ownedBusinessCount = await db.UserBusinessAccesses.CountAsync(access =>
                access.UserId == userId && access.BusinessTypeId == businessTypeId &&
                access.RoleId == ownerRoleId && access.BusinessEntityId != null && access.IsActive, ct);
            if (!alreadyOwnsBusiness && ownedBusinessCount >= tier.BusinessLimit)
                return false;
        }

        if (entityId is not null)
        {
            var ownerAccess = await db.UserBusinessAccesses
                .Where(access => access.BusinessTypeId == businessTypeId &&
                    access.BusinessEntityId == entityId && access.RoleId == ownerRoleId && access.IsActive)
                .Select(access => new { access.UserId, access.User.AccountTier })
                .FirstOrDefaultAsync(ct);
            var ownerTier = ownerAccess is null ? null : await db.AccountTierDefinitions.AsNoTracking()
                .FirstOrDefaultAsync(item => item.Code == ownerAccess.AccountTier, ct);
            if (ownerTier is not null)
            {
                var existingUserAccess = await db.UserBusinessAccesses.AnyAsync(access =>
                    access.UserId == userId && access.BusinessTypeId == businessTypeId &&
                    access.BusinessEntityId == entityId && access.IsActive, ct);
                var linkedUserCount = await db.UserBusinessAccesses
                    .Where(access => access.BusinessTypeId == businessTypeId &&
                        access.BusinessEntityId == entityId && access.IsActive)
                    .Select(access => access.UserId).Distinct().CountAsync(ct);
                if (!existingUserAccess && linkedUserCount >= ownerTier.UserLimit)
                    return false;
            }
        }

        // Check if access already exists; reactivate it if found
        var existing = await db.UserBusinessAccesses
            .FirstOrDefaultAsync(a =>
                a.UserId == userId &&
                a.BusinessTypeId == businessTypeId &&
                a.BusinessEntityId == entityId,
                ct);

        if (existing is not null)
        {
            existing.IsActive = true;
            existing.RoleId   = roleId;
        }
        else
        {
            db.UserBusinessAccesses.Add(new Models.UserBusinessAccess
            {
                UserId           = userId,
                BusinessTypeId   = businessTypeId,
                RoleId           = roleId,
                BusinessEntityId = entityId
            });
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<bool> RevokeBusinessAccessAsync(
        Guid userId, int businessTypeId, Guid? entityId, CancellationToken ct = default)
    {
        var access = await db.UserBusinessAccesses
            .FirstOrDefaultAsync(a =>
                a.UserId == userId &&
                a.BusinessTypeId == businessTypeId &&
                a.BusinessEntityId == entityId,
                ct);

        if (access is null) return false;

        // Soft-delete: mark as inactive rather than removing the record
        access.IsActive = false;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> SetUseAuthenticatorAsync(
        Guid userId, bool useAuthenticator, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return false;
        if (user.IsPlatformAdmin && !useAuthenticator) return false;

        if (user.UseAuthenticator == useAuthenticator) return true;

        user.UseAuthenticator = useAuthenticator;
        user.AuthenticatorChallengeHash = null;
        user.AuthenticatorChallengeExpiresAt = null;
        await db.RefreshTokens
            .Where(token => token.UserId == userId && !token.Revoked)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.Revoked, true), ct);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    private static AdminUserInfo ToAdminUserInfo(Models.User user, int activeLinkedUsers = 0)
        => new(
            user.Id,
            user.Email,
            user.FullName,
            user.Phone,
            user.IsActive,
            user.IsPlatformAdmin,
            user.UseAuthenticator,
            user.AccountTier,
            activeLinkedUsers,
            user.CreatedAt,
            user.DeletionScheduledAt,
            user.BusinessAccesses
                .Where(access => access.IsActive)
                .Select(access => new BusinessAccessInfo
                {
                    BusinessTypeSlug = access.BusinessType?.Slug ?? string.Empty,
                    BusinessTypeName = access.BusinessType?.Name ?? string.Empty,
                    Role = access.Role?.Name ?? string.Empty,
                    BusinessEntityId = access.BusinessEntityId
                }).ToList());

    private static bool IsEmailConstraintViolation(DbUpdateException exception)
    {
        if (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: { } constraintName
            })
            return constraintName.Contains("email", StringComparison.OrdinalIgnoreCase);

        return exception.InnerException?.Message.Contains(
            "users.email", StringComparison.OrdinalIgnoreCase) == true;
    }

}

public sealed record AdminUserInfo(
    Guid Id,
    string Email,
    string FullName,
    string? Phone,
    bool IsActive,
    bool IsPlatformAdmin,
    bool UseAuthenticator,
    string AccountTier,
    int ActiveLinkedUsers,
    DateTime CreatedAt,
    DateTime? DeletionScheduledAt,
    IReadOnlyList<BusinessAccessInfo> BusinessAccesses);

public sealed record AdminUserRequest(
    string Email,
    string FullName,
    string? Phone,
    string? Password,
    bool IsActive,
    bool IsPlatformAdmin,
    bool UseAuthenticator,
    string? AccountTier = null);

public sealed record UpdateAccountTierRequest(string Tier);


public enum AdminUserUpdateResult { Success, NotFound, EmailConflict, LastAdministrator, InvalidAccountTier }
public enum AdminUserDeleteResult { Success, NotFound, CannotDeleteSelf, LastAdministrator }
