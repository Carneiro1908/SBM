// Models/Inventory.cs and Models/InventoryMovement.cs

namespace SBM.BprApi.Models;

/// <summary>Raw material or supply item tracked in the bakery's stock.</summary>
public class InventoryItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Unit { get; set; } = string.Empty;    // kg, litre, unit
    public decimal Quantity { get; set; } = 0;
    public decimal MinQuantity { get; set; } = 0;       // triggers low-stock alert
    public decimal? CostPerUnit { get; set; }
    public int? ShelfLifeDays { get; set; }
    public bool IsActive { get; set; } = true;
    public string? SupplierName { get; set; }
    public string? SupplierContact { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Bakery Bakery { get; set; } = null!;
    public ICollection<InventoryMovement> Movements { get; set; } = [];
}

/// <summary>Audit record for each stock change (in or out).</summary>
public class InventoryMovement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InventoryItemId { get; set; }
    public Guid? StaffUserId { get; set; }

    /// <summary>Type: purchase, usage, adjustment, waste</summary>
    public string MovementType { get; set; } = string.Empty;

    /// <summary>Positive number = stock added; negative = stock removed.</summary>
    public decimal Quantity { get; set; }
    public decimal? UnitCost { get; set; }
    public string? Reference { get; set; }    // order ID, supplier invoice, etc.
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    public InventoryItem InventoryItem { get; set; } = null!;
}
