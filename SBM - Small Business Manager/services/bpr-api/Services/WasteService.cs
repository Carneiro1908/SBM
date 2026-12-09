// Services/WasteService.cs
// Handles waste tracking and shrinkage reports.

using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public record WasteSummary(
    decimal TotalLossAmount,
    int WasteRecordCount,
    IEnumerable<WasteRecord> Records
);

public interface IWasteService
{
    Task<WasteSummary> GetWasteReportAsync(Guid bakeryId, DateOnly? from, DateOnly? to, CancellationToken ct = default);
    Task<WasteRecord> RecordWasteAsync(WasteRecord record, CancellationToken ct = default);
}

public class WasteService(BakeryDbContext db) : IWasteService
{
    public async Task<WasteSummary> GetWasteReportAsync(
        Guid bakeryId, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var query = db.WasteRecords
            .Include(w => w.Product)
            .Include(w => w.InventoryItem)
            .Where(w => w.BakeryId == bakeryId);

        if (from.HasValue) query = query.Where(w => w.RecordedDate >= from.Value);
        if (to.HasValue)   query = query.Where(w => w.RecordedDate <= to.Value);

        var records = await query.OrderByDescending(w => w.RecordedDate).ToListAsync(ct);
        var totalLoss = records.Sum(r => r.EstimatedLossAmount);

        return new WasteSummary(totalLoss, records.Count, records);
    }

    public async Task<WasteRecord> RecordWasteAsync(WasteRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (record.Quantity <= 0 || record.ProductId.HasValue == record.InventoryItemId.HasValue ||
            record.Reason is not ("expired" or "damaged" or "day_old_unsold" or "overproduction"))
            throw new ArgumentException("The waste quantity must be greater than zero.");

        if (record.ProductId.HasValue)
        {
            var product = await db.Products.FirstOrDefaultAsync(item =>
                item.Id == record.ProductId.Value && item.BakeryId == record.BakeryId, ct);
            if (product is null)
                throw new ArgumentException("The product does not belong to this business.");
            record.EstimatedLossAmount = (product.CostPrice ?? product.Price) * record.Quantity;
        }
        else
        {
            var inventory = await db.InventoryItems.FirstOrDefaultAsync(item =>
                item.Id == record.InventoryItemId && item.BakeryId == record.BakeryId, ct);
            if (inventory is null)
                throw new ArgumentException("The inventory item does not belong to this business.");
            if (!inventory.CostPerUnit.HasValue)
                throw new ArgumentException("Set a unit cost for the inventory item before recording waste.");
            record.EstimatedLossAmount = inventory.CostPerUnit.Value * record.Quantity;
        }

        record.Bakery = null!;
        record.Product = null;
        record.InventoryItem = null;
        db.WasteRecords.Add(record);
        await db.SaveChangesAsync(ct);
        return record;
    }

}
