// Services/BakeryService.cs
// Handles bakery registration and settings management.

using Microsoft.EntityFrameworkCore;
using System.Data;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public interface IBakeryService
{
    Task<IEnumerable<Bakery>> GetAllAsync(
        Guid userId, bool isPlatformAdmin, IReadOnlyCollection<Guid> accessibleBusinessIds,
        CancellationToken ct = default);
    Task<IEnumerable<Bakery>> GetAllForAdminAsync(CancellationToken ct = default);
    Task<Bakery?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Bakery?> GetBySlugAsync(string slug, CancellationToken ct = default);
    Task<Bakery> CreateAsync(Bakery bakery, CancellationToken ct = default);
    Task<Bakery?> UpdateAsync(
        Guid id, Bakery updated, bool isPlatformAdmin, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<bool> DeleteIfUnassignedAsync(Guid id, CancellationToken ct = default);
    Task<int> DeleteScheduledBusinessesAsync(CancellationToken ct = default);
    Task<bool> SetActiveAsync(Guid id, bool isActive, CancellationToken ct = default);
    Task<bool> SetOwnerAsync(Guid id, Guid ownerUserId, CancellationToken ct = default);
    Task<BakerySettings?> GetSettingsAsync(Guid bakeryId, CancellationToken ct = default);
    Task<string?> GetTimezoneAsync(Guid bakeryId, CancellationToken ct = default);
    Task<string?> SetTimezoneAsync(Guid bakeryId, string timezone, CancellationToken ct = default);
    Task<BakerySettings> UpsertSettingsAsync(Guid bakeryId, BakerySettings settings, CancellationToken ct = default);

}

public class BakeryService(BakeryDbContext db) : IBakeryService
{
    public async Task<IEnumerable<Bakery>> GetAllAsync(
        Guid userId, bool isPlatformAdmin, IReadOnlyCollection<Guid> accessibleBusinessIds,
        CancellationToken ct = default)
    {
        var query = db.Bakeries.Where(bakery => bakery.IsActive);
        if (!isPlatformAdmin)
        {
            query = query.Where(bakery =>
                bakery.OwnerUserId == userId ||
                accessibleBusinessIds.Contains(bakery.Id) ||
                db.StaffMembers.Any(staff =>
                    staff.BakeryId == bakery.Id &&
                    staff.UserId == userId &&
                    staff.IsActive));
        }

        return await query.OrderBy(bakery => bakery.Name).ToListAsync(ct);
    }

    public async Task<IEnumerable<Bakery>> GetAllForAdminAsync(CancellationToken ct = default)
        => await db.Bakeries.OrderBy(bakery => bakery.Name).ToListAsync(ct);

    public async Task<Bakery?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var bakery = await db.Bakeries.AsNoTracking()
            .Include(b => b.Settings)
            .FirstOrDefaultAsync(b => b.Id == id, ct);
        return bakery;
    }

    public async Task<Bakery?> GetBySlugAsync(string slug, CancellationToken ct = default)
    {
        var bakery = await db.Bakeries.AsNoTracking()
            .Include(b => b.Settings)
            .FirstOrDefaultAsync(b => b.Slug == slug, ct);
        return bakery;
    }

    public async Task<Bakery> CreateAsync(Bakery bakery, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        // Create default settings when a new bakery is registered
        bakery.Settings = new BakerySettings
        {
            BakeryId                 = bakery.Id,
            AppointmentSlotMinutes   = 30,
            MaxConcurrentAppointments = 1,
            BookingWindowDays        = 30,
            MinNoticeHours           = 1,
            OnlineBookingEnabled     = true
        };
        bakery.Settings.Bakery = null!;
        bakery.Staff = [];
        bakery.BillingDueDate ??= bakery.CreatedAt.Date.AddDays(7);
        bakery.BillingPayments = [];
        bakery.ProductCategories = [];
        bakery.Products = [];
        bakery.Customers = [];
        bakery.Services = [];
        bakery.Appointments = [];
        bakery.Orders = [];
        bakery.InventoryItems = [];
        bakery.ProductionPlans = [];
        bakery.DeletionScheduledAt = null;

        db.Bakeries.Add(bakery);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return bakery;
    }

    public async Task<Bakery?> UpdateAsync(
        Guid id, Bakery updated, bool isPlatformAdmin, CancellationToken ct = default)
    {
        var existing = await db.Bakeries.FindAsync([id], ct);
        if (existing is null) return null;

        existing.Name           = updated.Name;
        existing.Description    = updated.Description;
        existing.Phone          = updated.Phone;
        existing.Email          = updated.Email;
        existing.AddressStreet  = updated.AddressStreet;
        existing.AddressCity    = updated.AddressCity;
        existing.AddressZip     = updated.AddressZip;
        existing.AddressCountry = updated.AddressCountry;
        existing.Latitude       = updated.Latitude;
        existing.Longitude      = updated.Longitude;
        if (isPlatformAdmin)
        {
            existing.OwnerUserId = updated.OwnerUserId;
            existing.IsActive = updated.IsActive;
            existing.Slug = updated.Slug;
            existing.BillingDueDate = updated.BillingDueDate;
            if (updated.IsActive)
                existing.DeletionScheduledAt = null;
        }
        existing.UpdatedAt      = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return existing;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var bakery = await db.Bakeries.FindAsync([id], ct);
        if (bakery is null) return false;

        // Soft-delete: mark as inactive
        bakery.IsActive = false;
        bakery.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> DeleteIfUnassignedAsync(Guid id, CancellationToken ct = default)
    {
        var bakery = await db.Bakeries.FindAsync([id], ct);
        if (bakery is null) return false;
        if (await db.StaffMembers.AnyAsync(staff => staff.BakeryId == id && staff.UserId != bakery.OwnerUserId, ct))
            throw new InvalidOperationException("A empresa tem colaboradores associados.");

        bakery.IsActive = false;
        bakery.DeletionScheduledAt ??= DateTime.UtcNow.AddDays(14);
        bakery.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<int> DeleteScheduledBusinessesAsync(CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var now = DateTime.UtcNow;
        var bakeryIds = await db.Bakeries
            .FromSqlInterpolated($"SELECT * FROM bakeries WHERE deletion_scheduled_at <= {now} FOR UPDATE")
            .ToListAsync(ct);
        var dueIds = bakeryIds.Select(bakery => bakery.Id).ToArray();
        if (dueIds.Length == 0)
        {
            await transaction.CommitAsync(ct);
            return 0;
        }

        // Remove restrictive cross-references first; remaining company-owned
        // records cascade from bakeries when the 30-day grace period expires.
        await db.Appointments.Where(item => dueIds.Contains(item.BakeryId)).ExecuteDeleteAsync(ct);
        await db.OrderItems.Where(item => db.Products
            .Any(product => dueIds.Contains(product.BakeryId) && product.Id == item.ProductId))
            .ExecuteDeleteAsync(ct);
        await db.Orders.Where(item => dueIds.Contains(item.BakeryId)).ExecuteDeleteAsync(ct);
        await db.ProductionPlans.Where(item => dueIds.Contains(item.BakeryId)).ExecuteDeleteAsync(ct);
        var deleted = await db.Bakeries
            .Where(bakery => dueIds.Contains(bakery.Id) && bakery.DeletionScheduledAt <= now)
            .ExecuteDeleteAsync(ct);
        await transaction.CommitAsync(ct);
        return deleted;
    }

    public async Task<bool> SetActiveAsync(
        Guid id, bool isActive, CancellationToken ct = default)
    {
        var bakery = await db.Bakeries.FindAsync([id], ct);
        if (bakery is null) return false;

        bakery.IsActive = isActive;
        if (isActive)
            bakery.DeletionScheduledAt = null;
        bakery.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> SetOwnerAsync(
        Guid id, Guid ownerUserId, CancellationToken ct = default)
    {
        if (ownerUserId == Guid.Empty)
            return false;

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var bakery = await db.Bakeries.FindAsync([id], ct);
        if (bakery is null) return false;


        bakery.OwnerUserId = ownerUserId;
        bakery.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    public async Task<BakerySettings?> GetSettingsAsync(Guid bakeryId, CancellationToken ct = default)
    {
        var settings = await db.BakerySettings.AsNoTracking()
            .FirstOrDefaultAsync(item => item.BakeryId == bakeryId, ct);
        return settings;
    }

    public async Task<string?> GetTimezoneAsync(Guid bakeryId, CancellationToken ct = default)
        => await db.Bakeries.AsNoTracking()
            .Where(bakery => bakery.Id == bakeryId)
            .Select(bakery => bakery.Timezone)
            .FirstOrDefaultAsync(ct);

    public async Task<string?> SetTimezoneAsync(Guid bakeryId, string timezone, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(timezone))
            throw new ArgumentException("Selecione um fuso horário válido.");

        try { _ = TimeZoneInfo.FindSystemTimeZoneById(timezone); }
        catch (TimeZoneNotFoundException) { throw new ArgumentException("Selecione um fuso horário válido."); }
        catch (InvalidTimeZoneException) { throw new ArgumentException("Selecione um fuso horário válido."); }

        var bakery = await db.Bakeries.FirstOrDefaultAsync(item => item.Id == bakeryId, ct);
        if (bakery is null) return null;
        bakery.Timezone = timezone;
        bakery.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return bakery.Timezone;
    }

    public async Task<BakerySettings> UpsertSettingsAsync(
        Guid bakeryId, BakerySettings settings, CancellationToken ct = default)
    {
        if (settings.AppointmentSlotMinutes is < 5 or > 240 ||
            settings.MaxConcurrentAppointments is < 1 or > 100 ||
            settings.BookingWindowDays is < 1 or > 365 ||
            settings.MinNoticeHours is < 0 or > 8760)
            throw new ArgumentException("Appointment settings are outside the supported ranges.");

        var existing = await db.BakerySettings.FindAsync([bakeryId], ct);
        if (existing is null)
        {
            settings.BakeryId = bakeryId;
            settings.Bakery = null!;
            db.BakerySettings.Add(settings);
        }
        else
        {
            existing.WorkingHours               = settings.WorkingHours;
            existing.AppointmentSlotMinutes     = settings.AppointmentSlotMinutes;
            existing.MaxConcurrentAppointments  = settings.MaxConcurrentAppointments;
            existing.BookingWindowDays          = settings.BookingWindowDays;
            existing.MinNoticeHours             = settings.MinNoticeHours;
            existing.OnlineBookingEnabled       = settings.OnlineBookingEnabled;
            existing.CancellationPolicy         = settings.CancellationPolicy;

            existing.UpdatedAt                  = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        var result = existing ?? settings;
        return result;
    }
}
