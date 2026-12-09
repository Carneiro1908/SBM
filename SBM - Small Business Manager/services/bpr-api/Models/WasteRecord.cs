// Models/WasteRecord.cs
// Tracks shrinkage, expired products, and day-old waste.

namespace SBM.BprApi.Models;

public class WasteRecord
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public Guid? ProductId { get; set; }
    public Guid? InventoryItemId { get; set; }
    public decimal Quantity { get; set; }
    public string Unit { get; set; } = "unit";
    public decimal EstimatedLossAmount { get; set; }

    /// <summary>
    /// Reason: expired, damaged, day_old_unsold, overproduction
    /// </summary>
    public string Reason { get; set; } = "expired";
    public DateOnly RecordedDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public string? Notes { get; set; }

    // Navigation properties
    public Bakery Bakery { get; set; } = null!;
    public Product? Product { get; set; }
    public InventoryItem? InventoryItem { get; set; }
}
