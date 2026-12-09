// Models/Bakery.cs

namespace SBM.BprApi.Models;

public class Bakery
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OwnerUserId { get; set; }          // references users.id in auth DB
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string BusinessTypeSlug { get; set; } = "bakery";
    public string? Description { get; set; }
    public string? LogoUrl { get; set; }
    public string? CoverImageUrl { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? AddressStreet { get; set; }
    public string? AddressCity { get; set; }
    public string? AddressZip { get; set; }
    public string AddressCountry { get; set; } = "Portugal";
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public string Currency { get; set; } = "EUR";
    public string Timezone { get; set; } = "Europe/Lisbon";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? DeletionScheduledAt { get; set; }
    public string BillingPlan { get; set; } = "monthly";
    public DateTime? BillingDueDate { get; set; }

    // Navigation properties
    public BakerySettings? Settings { get; set; }
    public ICollection<StaffMember> Staff { get; set; } = [];
    public ICollection<ProductCategory> ProductCategories { get; set; } = [];
    public ICollection<Product> Products { get; set; } = [];
    public ICollection<Customer> Customers { get; set; } = [];
    public ICollection<Service> Services { get; set; } = [];
    public ICollection<Appointment> Appointments { get; set; } = [];
    public ICollection<Order> Orders { get; set; } = [];
    public ICollection<InventoryItem> InventoryItems { get; set; } = [];
    public ICollection<ProductionPlan> ProductionPlans { get; set; } = [];
    public ICollection<BakeryBillingPayment> BillingPayments { get; set; } = [];
}
