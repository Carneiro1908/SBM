// Models/FinancialTransaction.cs

namespace SBM.BprApi.Models;

/// <summary>
/// A single entry in the bakery's financial ledger.
/// Covers both income (sales) and expenses (rent, supplies, payroll).
/// </summary>
public class FinancialTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public Guid? OrderId { get; set; }

    /// <summary>Type: income or expense</summary>
    public string Type { get; set; } = string.Empty;

    /// <summary>Category: sales, payroll, rent, supplies, other</summary>
    public string? Category { get; set; }
    public decimal Amount { get; set; }
    public string? Description { get; set; }
    public DateOnly TransactionDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public string? PaymentMethod { get; set; }
    public string? Reference { get; set; }     // receipt, invoice number
    public Guid? CreatedBy { get; set; }       // staff user ID
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Bakery Bakery { get; set; } = null!;
    public Order? Order { get; set; }
}
