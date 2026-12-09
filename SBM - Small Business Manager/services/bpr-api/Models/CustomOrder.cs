namespace SBM.BprApi.Models;

public sealed class CustomOrder
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public Guid CustomerId { get; set; }
    public string Size { get; set; } = string.Empty;
    public int PortionCount { get; set; }
    public string Flavor { get; set; } = string.Empty;
    public string? Filling { get; set; }
    public string Decoration { get; set; } = string.Empty;
    public string? ReferenceImageDataUrl { get; set; }
    public DateTime PickupAt { get; set; }
    public decimal DepositAmount { get; set; }
    public decimal DepositPaid { get; set; }
    public string Status { get; set; } = "awaiting_approval";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public Bakery Bakery { get; set; } = null!;
    public Customer Customer { get; set; } = null!;
}
