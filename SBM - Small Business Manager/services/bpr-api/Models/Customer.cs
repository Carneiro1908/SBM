// Models/Customer.cs and Models/LoyaltyAccount.cs

namespace SBM.BprApi.Models;

public class Customer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public Guid? UserId { get; set; }          // optional: platform user account
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Bakery Bakery { get; set; } = null!;
    public LoyaltyAccount? LoyaltyAccount { get; set; }
    public ICollection<Appointment> Appointments { get; set; } = [];
    public ICollection<Order> Orders { get; set; } = [];
}

public class LoyaltyAccount
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CustomerId { get; set; }
    public Guid BakeryId { get; set; }
    public int PointsBalance { get; set; } = 0;
    public int TotalEarned { get; set; } = 0;
    public int TotalRedeemed { get; set; } = 0;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    public Customer Customer { get; set; } = null!;
}
