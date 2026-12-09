namespace SBM.BprApi.Models;

public sealed class Supplier
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public Bakery Bakery { get; set; } = null!;
}

public sealed class PurchaseOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public Guid SupplierId { get; set; }
    public string Status { get; set; } = "draft";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? OrderedAt { get; set; }
    public DateTime? ExpectedAt { get; set; }
    public DateTime? LastReceivedAt { get; set; }
    public string? Notes { get; set; }
    public Bakery Bakery { get; set; } = null!;
    public Supplier Supplier { get; set; } = null!;
    public ICollection<PurchaseOrderLine> Lines { get; set; } = [];
}

public sealed class PurchaseOrderLine
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseOrderId { get; set; }
    public Guid InventoryItemId { get; set; }
    public decimal OrderedQuantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal UnitCost { get; set; }
    public PurchaseOrder PurchaseOrder { get; set; } = null!;
    public InventoryItem InventoryItem { get; set; } = null!;
}
