using Microsoft.EntityFrameworkCore;
using SBM.AuthApi.Data;
using SBM.AuthApi.Models;

namespace SBM.AuthApi.Services;

public sealed class AccountBootstrapper(AuthDbContext db, IConfiguration configuration)
{
    public async Task EnsureInitialAccountsAsync(CancellationToken ct = default)
    {
        var adminEmail = configuration["Bootstrap:Admin:Email"]?.Trim();
        var testEmail = configuration["Bootstrap:Test:Email"]?.Trim();
        if (string.Equals(adminEmail, testEmail, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Admin and test account emails must be different.");

        var admin = await EnsureAccountAsync("Bootstrap:Admin", isAdmin: true, ct);
        var test = await EnsureAccountAsync("Bootstrap:Test", isAdmin: false, ct);

        var bakery = await db.BusinessTypes.FirstOrDefaultAsync(
            type => type.Slug == "bakery", ct);
        var ownerRole = await db.Roles.FirstOrDefaultAsync(role => role.Name == "owner", ct);
        if (bakery is null || ownerRole is null)
            throw new InvalidOperationException("The bakery business type and owner role must be seeded before account bootstrap.");

        var configuredEntityId = configuration["Bootstrap:Test:BusinessEntityId"];
        Guid? businessEntityId = null;
        if (!string.IsNullOrWhiteSpace(configuredEntityId))
        {
            if (!Guid.TryParse(configuredEntityId, out var parsedEntityId))
                throw new InvalidOperationException("Bootstrap test account business entity ID must be a valid GUID.");
            businessEntityId = parsedEntityId;
        }
        await EnsureBusinessAccessAsync(test, bakery.Id, ownerRole.Id, businessEntityId, ct);

        if (admin.Id == test.Id)
            throw new InvalidOperationException("Admin and test account emails must be different.");
    }

    private async Task<User> EnsureAccountAsync(
        string section, bool isAdmin, CancellationToken ct)
    {
        var email = configuration[$"{section}:Email"]?.Trim().ToLowerInvariant();
        var fullName = configuration[$"{section}:FullName"]?.Trim();
        var password = configuration[$"{section}:Password"];
        if (string.IsNullOrWhiteSpace(email) ||
            !System.Net.Mail.MailAddress.TryCreate(email, out _) ||
            string.IsNullOrWhiteSpace(fullName) ||
            string.IsNullOrWhiteSpace(password) ||
            password.Length < 16)
        {
            throw new InvalidOperationException(
                $"{section} requires a valid email, full name, and password of at least 16 characters.");
        }

        var user = await db.Users.FirstOrDefaultAsync(
            account => account.Email.Trim().ToLower() == email, ct);
        var isNew = user is null;
        user ??= new User
        {
            Id = Guid.TryParse(configuration[$"{section}:UserId"], out var userId)
                ? userId
                : Guid.NewGuid(),
            Email = email,
            FullName = fullName,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12)
        };

        var wasLegacyAdmin = isAdmin && !user.IsPlatformAdmin;
        user.Email = email;
        user.FullName = fullName;
        user.IsActive = true;
        user.IsEmailVerified = true;
        user.IsPlatformAdmin = isAdmin;
        user.UseAuthenticator = isAdmin;
        if (isNew || wasLegacyAdmin ||
            configuration.GetValue<bool>("Bootstrap:SyncPasswords"))
        {
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(password, workFactor: 12);
        }

        if (isNew)
            db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return user;
    }

    private async Task EnsureBusinessAccessAsync(
        User user, int businessTypeId, int roleId, Guid? entityId, CancellationToken ct)
    {
        var exists = await db.UserBusinessAccesses.AnyAsync(access =>
            access.UserId == user.Id &&
            access.BusinessTypeId == businessTypeId &&
            access.BusinessEntityId == entityId &&
            access.IsActive, ct);
        if (exists)
            return;

        db.UserBusinessAccesses.Add(new UserBusinessAccess
        {
            UserId = user.Id,
            BusinessTypeId = businessTypeId,
            RoleId = roleId,
            BusinessEntityId = entityId
        });
        await db.SaveChangesAsync(ct);
    }
}
