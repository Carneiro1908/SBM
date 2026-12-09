// Services/ServiceService.cs
// Handles business logic for bakery bookable services.

using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public interface IServiceService
{
    Task<IEnumerable<Service>> GetByBakeryAsync(Guid bakeryId, CancellationToken ct = default);
    Task<Service?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Service?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
    Task<Service> CreateAsync(Service service, CancellationToken ct = default);
    Task<Service?> UpdateAsync(Guid id, Service updated, CancellationToken ct = default);
    Task<Service?> UpdateAsync(Guid bakeryId, Guid id, Service updated, CancellationToken ct = default);
    Task<bool> DeactivateAsync(Guid id, CancellationToken ct = default);
    Task<bool> DeactivateAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
}

public class ServiceService(BakeryDbContext db) : IServiceService
{
    public async Task<IEnumerable<Service>> GetByBakeryAsync(
        Guid bakeryId, CancellationToken ct = default)
        => await db.Services
            .Where(s => s.BakeryId == bakeryId && s.IsActive)
            .OrderBy(s => s.Name)
            .ToListAsync(ct);

    public async Task<Service?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.Services.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<Service?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
        => await db.Services.FirstOrDefaultAsync(s => s.Id == id && s.BakeryId == bakeryId, ct);

    public async Task<Service> CreateAsync(Service service, CancellationToken ct = default)
    {
        Validate(service);
        service.Bakery = null!;
        service.Appointments = [];
        db.Services.Add(service);
        await db.SaveChangesAsync(ct);
        return service;
    }

    public async Task<Service?> UpdateAsync(Guid id, Service updated, CancellationToken ct = default)
        => await UpdateAsyncCore(null, id, updated, ct);

    public async Task<Service?> UpdateAsync(Guid bakeryId, Guid id, Service updated, CancellationToken ct = default)
        => await UpdateAsyncCore(bakeryId, id, updated, ct);

    private async Task<Service?> UpdateAsyncCore(Guid? bakeryId, Guid id, Service updated, CancellationToken ct)
    {
        Validate(updated);
        var existing = await db.Services.FirstOrDefaultAsync(
            service => service.Id == id && (!bakeryId.HasValue || service.BakeryId == bakeryId), ct);
        if (existing is null) return null;

        existing.Name            = updated.Name;
        existing.Description     = updated.Description;
        existing.Price           = updated.Price;
        existing.DurationMinutes = updated.DurationMinutes;
        existing.IsOnline        = updated.IsOnline;
        existing.Color           = updated.Color;
        existing.IsActive        = updated.IsActive;

        await db.SaveChangesAsync(ct);
        return existing;
    }

    public async Task<bool> DeactivateAsync(Guid id, CancellationToken ct = default)
        => await DeactivateAsyncCore(null, id, ct);

    public async Task<bool> DeactivateAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
        => await DeactivateAsyncCore(bakeryId, id, ct);

    private async Task<bool> DeactivateAsyncCore(Guid? bakeryId, Guid id, CancellationToken ct)
    {
        var service = await db.Services.FirstOrDefaultAsync(
            item => item.Id == id && (!bakeryId.HasValue || item.BakeryId == bakeryId), ct);
        if (service is null) return false;

        service.IsActive = false;
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static void Validate(Service service)
    {
        if (string.IsNullOrWhiteSpace(service.Name) || service.Name.Trim().Length > 255 ||
            service.DurationMinutes is < 1 or > 1440 || service.Price < 0)
            throw new ArgumentException("Service name, duration, or price is invalid.");
    }
}
