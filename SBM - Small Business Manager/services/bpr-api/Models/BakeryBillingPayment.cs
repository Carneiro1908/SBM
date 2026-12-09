namespace SBM.BprApi.Models;

public sealed class BakeryBillingPayment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public DateTime PaidAt { get; set; }
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Bakery Bakery { get; set; } = null!;
}
