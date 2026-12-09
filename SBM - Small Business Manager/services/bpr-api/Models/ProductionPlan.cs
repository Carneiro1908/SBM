// Models/ProductionPlan.cs

namespace SBM.BprApi.Models;

public class ProductionInventoryDeduction
{
    public Guid InventoryItemId { get; set; }
    public decimal Quantity { get; set; }
}

/// <summary>
/// A planned baking run for a product on a specific day and shift.
/// Used to schedule daily production and compare planned vs actual output.
/// </summary>
public class ProductionPlan
{
    public List<ProductionInventoryDeduction> StartDeductions { get; set; } = [];
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public Guid ProductId { get; set; }
    public DateOnly PlannedFor { get; set; }

    /// <summary>Shift: morning, afternoon, evening</summary>
    public string Shift { get; set; } = "morning";
    public TimeOnly? PlannedStartTime { get; set; }
    public int? FermentationDurationMinutes { get; set; }
    public decimal PlannedQty { get; set; }
    public decimal? ProducedQty { get; set; }

    /// <summary>Status: planned, in_progress, done, cancelled</summary>
    public string Status { get; set; } = "planned";
    public string? Notes { get; set; }
    public List<Guid> NotificationStaffIds { get; set; } = [];
    public bool NotifyOwner { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Bakery Bakery { get; set; } = null!;
    public Product Product { get; set; } = null!;
}
