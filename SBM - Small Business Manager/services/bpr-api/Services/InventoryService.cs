// Services/InventoryService.cs

using Microsoft.EntityFrameworkCore;
using System.Data;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public interface IInventoryService
{
    Task<IEnumerable<InventoryItem>> GetByBakeryAsync(Guid bakeryId, bool lowStockOnly = false, CancellationToken ct = default);
    Task<InventoryItem?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<InventoryItem?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
    Task<InventoryItem> CreateAsync(InventoryItem item, CancellationToken ct = default);
    Task<InventoryItem?> UpdateAsync(Guid id, InventoryItem updated, CancellationToken ct = default);
    Task<InventoryItem?> UpdateAsync(Guid bakeryId, Guid id, InventoryItem updated, CancellationToken ct = default);
    Task<bool> DeactivateAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
    Task<InventoryMovement> RecordMovementAsync(InventoryMovement movement, CancellationToken ct = default);
    Task<InventoryMovement> RecordMovementAsync(Guid bakeryId, Guid itemId, InventoryMovement movement, CancellationToken ct = default);
    Task<IEnumerable<InventoryMovement>> GetMovementsAsync(Guid itemId, CancellationToken ct = default);
    Task<IEnumerable<InventoryMovement>> GetMovementsAsync(Guid bakeryId, Guid itemId, CancellationToken ct = default);
}

public class InventoryService(BakeryDbContext db) : IInventoryService
{
    public async Task<IEnumerable<InventoryItem>> GetByBakeryAsync(
        Guid bakeryId, bool lowStockOnly = false, CancellationToken ct = default)
    {
        var query = db.InventoryItems.Where(i => i.BakeryId == bakeryId && i.IsActive);

        if (lowStockOnly)
            query = query.Where(i => i.Quantity <= i.MinQuantity);

        return await query.OrderBy(i => i.Name).ToListAsync(ct);
    }

    public async Task<InventoryItem?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.InventoryItems.FindAsync([id], ct);

    public async Task<InventoryItem?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
        => await db.InventoryItems.FirstOrDefaultAsync(item => item.Id == id && item.BakeryId == bakeryId, ct);

    public async Task<InventoryItem> CreateAsync(InventoryItem item, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(item.Name) || item.Name.Length > 255 ||
            string.IsNullOrWhiteSpace(item.Unit) || item.Unit.Length > 20 ||
            item.Quantity < 0 || item.MinQuantity < 0 || item.CostPerUnit < 0 || item.ShelfLifeDays is < 1 or > 3650)
            throw new ArgumentException("Os dados do artigo de inventário são inválidos.");

        item.Bakery = null!;
        item.Movements = [];
        db.InventoryItems.Add(item);
        await db.SaveChangesAsync(ct);
        return item;
    }

    public async Task<InventoryItem?> UpdateAsync(Guid id, InventoryItem updated, CancellationToken ct = default)
        => await UpdateAsyncCore(null, id, updated, ct);

    public async Task<InventoryItem?> UpdateAsync(Guid bakeryId, Guid id, InventoryItem updated, CancellationToken ct = default)
        => await UpdateAsyncCore(bakeryId, id, updated, ct);

    private async Task<InventoryItem?> UpdateAsyncCore(Guid? bakeryId, Guid id, InventoryItem updated, CancellationToken ct)
    {
        var existing = await db.InventoryItems.FirstOrDefaultAsync(
            item => item.Id == id && (!bakeryId.HasValue || item.BakeryId == bakeryId), ct);
        if (existing is null) return null;
        if (string.IsNullOrWhiteSpace(updated.Name) || updated.Name.Length > 255 ||
            string.IsNullOrWhiteSpace(updated.Unit) || updated.Unit.Length > 20 ||
            updated.MinQuantity < 0 || updated.CostPerUnit < 0 || updated.ShelfLifeDays is < 1 or > 3650)
            throw new ArgumentException("Os dados do artigo de inventário são inválidos.");

        existing.Name            = updated.Name;
        existing.Description     = updated.Description;
        existing.Unit            = updated.Unit;
        existing.MinQuantity     = updated.MinQuantity;
        existing.CostPerUnit     = updated.CostPerUnit;
        existing.SupplierName    = updated.SupplierName;
        existing.SupplierContact = updated.SupplierContact;
        existing.UpdatedAt       = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return existing;
    }

    public async Task<bool> DeactivateAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
    {
        var item = await db.InventoryItems.FirstOrDefaultAsync(i => i.Id == id && i.BakeryId == bakeryId && i.IsActive, ct);
        if (item is null) return false;
        item.IsActive = false;
        item.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<InventoryMovement> RecordMovementAsync(
        InventoryMovement movement, CancellationToken ct = default)
        => await RecordMovementAsyncCore(null, movement.InventoryItemId, movement, ct);

    public async Task<InventoryMovement> RecordMovementAsync(
        Guid bakeryId, Guid itemId, InventoryMovement movement, CancellationToken ct = default)
        => await RecordMovementAsyncCore(bakeryId, itemId, movement, ct);

    private async Task<InventoryMovement> RecordMovementAsyncCore(
        Guid? bakeryId, Guid itemId, InventoryMovement movement, CancellationToken ct)
    {
        if (movement.Quantity == 0)
            throw new ArgumentException("A quantidade do movimento tem de ser diferente de zero.");

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var now = DateTime.UtcNow;
        // The quantity predicate is evaluated by PostgreSQL against the current
        // row value, so concurrent withdrawals cannot drive stock below zero.
        var updated = await db.InventoryItems
            .Where(item => item.Id == itemId && item.IsActive &&
                (!bakeryId.HasValue || item.BakeryId == bakeryId) &&
                item.Quantity + movement.Quantity >= 0)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(item => item.Quantity, item => item.Quantity + movement.Quantity)
                .SetProperty(item => item.UpdatedAt, now), ct);

        if (updated == 0)
        {
            var item = await db.InventoryItems.AsNoTracking().FirstOrDefaultAsync(
                inventory => inventory.Id == itemId && (!bakeryId.HasValue || inventory.BakeryId == bakeryId), ct);
            if (item is null)
                throw new ArgumentException("Inventory item not found.");
            if (!item.IsActive)
                throw new ArgumentException("Este insumo foi removido do inventário.");
            throw new SBM.BprApi.Middleware.DomainConflictException("O movimento excede o stock disponível.");
        }

        // ExecuteUpdate bypasses EF's change tracker. Keep any instance already
        // loaded in this unit of work in sync, otherwise a later SaveChanges or
        // a same-context read could observe stale inventory.
        var trackedItem = db.InventoryItems.Local.FirstOrDefault(item => item.Id == itemId);
        if (trackedItem is not null)
        {
            var quantity = db.Entry(trackedItem).Property(item => item.Quantity);
            quantity.CurrentValue += movement.Quantity;
            quantity.OriginalValue = quantity.CurrentValue;
            var updatedAt = db.Entry(trackedItem).Property(item => item.UpdatedAt);
            updatedAt.CurrentValue = now;
            updatedAt.OriginalValue = now;
        }

        movement.InventoryItemId = itemId;
        movement.InventoryItem = null!;
        db.InventoryMovements.Add(movement);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return movement;
    }

    public async Task<IEnumerable<InventoryMovement>> GetMovementsAsync(
        Guid itemId, CancellationToken ct = default)
        => await db.InventoryMovements
            .Where(m => m.InventoryItemId == itemId)
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync(ct);

    public async Task<IEnumerable<InventoryMovement>> GetMovementsAsync(
        Guid bakeryId, Guid itemId, CancellationToken ct = default)
        => await db.InventoryMovements
            .Where(m => m.InventoryItemId == itemId && m.InventoryItem.BakeryId == bakeryId)
            .OrderByDescending(m => m.CreatedAt)
            .ToListAsync(ct);
}
