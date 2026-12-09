// Data/BakeryDbContext.cs
// Entity Framework Core context for the bakery database.

using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Models;

namespace SBM.BprApi.Data;

public class BakeryDbContext(DbContextOptions<BakeryDbContext> options) : DbContext(options)
{
    public DbSet<Bakery> Bakeries => Set<Bakery>();
    public DbSet<BakerySettings> BakerySettings => Set<BakerySettings>();
    public DbSet<StaffMember> StaffMembers => Set<StaffMember>();
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<LoyaltyAccount> LoyaltyAccounts => Set<LoyaltyAccount>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<InventoryItem> InventoryItems => Set<InventoryItem>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
    public DbSet<ProductionPlan> ProductionPlans => Set<ProductionPlan>();
    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();
    public DbSet<FinancialTransaction> FinancialTransactions => Set<FinancialTransaction>();
    public DbSet<WasteRecord> WasteRecords => Set<WasteRecord>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();
    public DbSet<AccountTier> AccountTiers => Set<AccountTier>();
    public DbSet<AccountTierDefinition> AccountTierDefinitions => Set<AccountTierDefinition>();
    public DbSet<PlatformNotificationSettings> PlatformNotificationSettings => Set<PlatformNotificationSettings>();
    public DbSet<BakeryBillingPayment> BakeryBillingPayments => Set<BakeryBillingPayment>();
    public DbSet<CustomOrder> CustomOrders => Set<CustomOrder>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ----- Bakery -----
        modelBuilder.Entity<Bakery>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.HasIndex(b => b.Slug).IsUnique();
            entity.HasIndex(b => b.DeletionScheduledAt);
            entity.Property(b => b.Name).HasMaxLength(255).IsRequired();
            entity.Property(b => b.Slug).HasMaxLength(100).IsRequired();
            entity.Property(b => b.BusinessTypeSlug).HasMaxLength(50).HasDefaultValue("bakery").IsRequired();
            entity.Property(b => b.Currency).HasMaxLength(3);
            entity.Property(b => b.BillingPlan).HasMaxLength(20).HasDefaultValue("monthly").IsRequired();
        });

        modelBuilder.Entity<BakeryBillingPayment>(entity =>
        {
            entity.HasKey(payment => payment.Id);
            entity.Property(payment => payment.Amount).HasPrecision(10, 2);
            entity.Property(payment => payment.Reference).HasMaxLength(255);
            entity.HasIndex(payment => new { payment.BakeryId, payment.PaidAt });
            entity.HasOne(payment => payment.Bakery).WithMany(bakery => bakery.BillingPayments)
                .HasForeignKey(payment => payment.BakeryId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AccountTierDefinition>(entity =>
        {
            entity.ToTable("account_tier_definitions");
            entity.HasKey(tier => tier.Code);
            entity.Property(tier => tier.Code).HasMaxLength(50).IsRequired();
            entity.Property(tier => tier.Name).HasMaxLength(100).IsRequired();
            entity.Property(tier => tier.Classification).HasMaxLength(20).IsRequired();
            entity.HasData(
                new AccountTierDefinition { Code = "basic", Name = "Basic", Classification = "commercial", BusinessLimit = 1, UserLimit = 3, UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new AccountTierDefinition { Code = "pro", Name = "Pro", Classification = "commercial", BusinessLimit = 3, UserLimit = 10, UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new AccountTierDefinition { Code = "business", Name = "Business", Classification = "commercial", BusinessLimit = 10, UserLimit = 50, UpdatedAt = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) });
        });

        // ----- BakerySettings (one-to-one) -----
        modelBuilder.Entity<BakerySettings>(entity =>
        {
            entity.HasKey(s => s.BakeryId);
            entity.HasOne(s => s.Bakery)
                  .WithOne(b => b.Settings)
                  .HasForeignKey<BakerySettings>(s => s.BakeryId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.Property(s => s.WorkingHours).HasColumnType("jsonb");
            entity.Property(s => s.NtfyTopicProtected).HasMaxLength(1000);
        });

        // ----- StaffMember -----
        modelBuilder.Entity<StaffMember>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.NtfyTopicProtected).HasMaxLength(1000);
            entity.Property(s => s.Salary).HasPrecision(10, 2);
            entity.HasIndex(s => new { s.BakeryId, s.UserId }).IsUnique();
            entity.HasOne(s => s.Bakery)
                  .WithMany(b => b.Staff)
                  .HasForeignKey(s => s.BakeryId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ----- ProductCategory -----
        modelBuilder.Entity<ProductCategory>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.HasOne(c => c.Bakery)
                  .WithMany(b => b.ProductCategories)
                  .HasForeignKey(c => c.BakeryId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ----- Product -----
        modelBuilder.Entity<Product>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Price).HasPrecision(10, 2);
            entity.Property(p => p.CostPrice).HasPrecision(10, 2);
            entity.Property(p => p.NutritionInfo).HasColumnType("jsonb");
            entity.HasOne(p => p.Bakery)
                  .WithMany(b => b.Products)
                  .HasForeignKey(p => p.BakeryId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(p => p.Category)
                  .WithMany(c => c.Products)
                  .HasForeignKey(p => p.CategoryId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<RecipeIngredient>(entity =>
        {
            entity.ToTable("recipe_ingredients");
            entity.HasKey(item => item.Id);
            entity.HasIndex(item => new { item.ProductId, item.InventoryItemId }).IsUnique();
            entity.Property(item => item.QuantityPerUnit).HasPrecision(10, 3);
            entity.HasOne(item => item.Product).WithMany(product => product.RecipeIngredients)
                .HasForeignKey(item => item.ProductId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(item => item.InventoryItem).WithMany()
                .HasForeignKey(item => item.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        });

        // ----- Customer -----
        modelBuilder.Entity<Customer>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.HasIndex(c => new { c.BakeryId, c.Email }).IsUnique().HasFilter("email IS NOT NULL");
            entity.HasOne(c => c.Bakery)
                  .WithMany(b => b.Customers)
                  .HasForeignKey(c => c.BakeryId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ----- LoyaltyAccount (one-to-one) -----
        modelBuilder.Entity<LoyaltyAccount>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.HasOne(l => l.Customer)
                  .WithOne(c => c.LoyaltyAccount)
                  .HasForeignKey<LoyaltyAccount>(l => l.CustomerId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ----- Service -----
        modelBuilder.Entity<Service>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Price).HasPrecision(10, 2);
            entity.HasOne(s => s.Bakery)
                  .WithMany(b => b.Services)
                  .HasForeignKey(s => s.BakeryId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ----- Appointment -----
        modelBuilder.Entity<Appointment>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.NotificationStaffIds).HasColumnType("jsonb");
            entity.HasOne(a => a.Bakery)
                  .WithMany(b => b.Appointments)
                  .HasForeignKey(a => a.BakeryId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(a => a.Service)
                  .WithMany(s => s.Appointments)
                  .HasForeignKey(a => a.ServiceId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.Customer)
                  .WithMany(c => c.Appointments)
                  .HasForeignKey(a => a.CustomerId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(a => a.StaffMember)
                  .WithMany(s => s.Appointments)
                  .HasForeignKey(a => a.StaffMemberId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        // ----- Order -----
        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.OrderNumber).ValueGeneratedOnAdd();
            entity.Property(o => o.Subtotal).HasPrecision(10, 2);
            entity.Property(o => o.DiscountAmount).HasPrecision(10, 2);
            entity.Property(o => o.TaxAmount).HasPrecision(10, 2);
            entity.Property(o => o.TotalAmount).HasPrecision(10, 2);
            entity.HasOne(o => o.Bakery)
                  .WithMany(b => b.Orders)
                  .HasForeignKey(o => o.BakeryId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(o => o.Customer)
                  .WithMany(c => c.Orders)
                  .HasForeignKey(o => o.CustomerId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // ----- OrderItem -----
        modelBuilder.Entity<OrderItem>(entity =>
        {
            entity.HasKey(i => i.Id);
            entity.Property(i => i.Quantity).HasPrecision(10, 3);
            entity.Property(i => i.UnitPrice).HasPrecision(10, 2);
            entity.Property(i => i.TotalPrice).HasPrecision(10, 2);
            entity.HasOne(i => i.Order)
                  .WithMany(o => o.Items)
                  .HasForeignKey(i => i.OrderId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(i => i.Product)
                  .WithMany(p => p.OrderItems)
                  .HasForeignKey(i => i.ProductId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<CustomOrder>(entity =>
        {
            entity.ToTable("custom_orders");
            entity.HasKey(order => order.Id);
            entity.Property(order => order.DepositAmount).HasPrecision(10, 2);
            entity.Property(order => order.DepositPaid).HasPrecision(10, 2);
            entity.Property(order => order.Size).HasMaxLength(80).IsRequired();
            entity.Property(order => order.Flavor).HasMaxLength(160).IsRequired();
            entity.Property(order => order.Filling).HasMaxLength(160);
            entity.Property(order => order.Decoration).HasMaxLength(2000).IsRequired();
            entity.Property(order => order.Status).HasMaxLength(30).IsRequired();
            entity.HasIndex(order => new { order.BakeryId, order.PickupAt }).HasDatabaseName("ix_custom_orders_bakery_pickup");
            entity.HasOne(order => order.Bakery).WithMany().HasForeignKey(order => order.BakeryId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(order => order.Customer).WithMany().HasForeignKey(order => order.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Supplier>(entity =>
        {
            entity.ToTable("suppliers");
            entity.HasKey(supplier => supplier.Id);
            entity.Property(supplier => supplier.Name).HasMaxLength(160).IsRequired();
            entity.Property(supplier => supplier.Email).HasMaxLength(254);
            entity.Property(supplier => supplier.Phone).HasMaxLength(50);
            entity.Property(supplier => supplier.Address).HasMaxLength(500);
            entity.Property(supplier => supplier.Notes).HasMaxLength(1000);
            entity.HasIndex(supplier => new { supplier.BakeryId, supplier.Name }).HasDatabaseName("ix_suppliers_bakery_name");
            entity.HasOne(supplier => supplier.Bakery).WithMany().HasForeignKey(supplier => supplier.BakeryId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PurchaseOrder>(entity =>
        {
            entity.ToTable("purchase_orders");
            entity.HasKey(order => order.Id);
            entity.Property(order => order.Status).HasMaxLength(30).IsRequired();
            entity.Property(order => order.Notes).HasMaxLength(1000);
            entity.HasIndex(order => new { order.BakeryId, order.CreatedAt }).HasDatabaseName("ix_purchase_orders_bakery_created");
            entity.HasOne(order => order.Bakery).WithMany().HasForeignKey(order => order.BakeryId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(order => order.Supplier).WithMany().HasForeignKey(order => order.SupplierId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseOrderLine>(entity =>
        {
            entity.ToTable("purchase_order_lines");
            entity.HasKey(line => line.Id);
            entity.Property(line => line.OrderedQuantity).HasPrecision(10, 3);
            entity.Property(line => line.ReceivedQuantity).HasPrecision(10, 3);
            entity.Property(line => line.UnitCost).HasPrecision(10, 4);
            entity.HasIndex(line => new { line.PurchaseOrderId, line.InventoryItemId }).IsUnique();
            entity.HasOne(line => line.PurchaseOrder).WithMany(order => order.Lines).HasForeignKey(line => line.PurchaseOrderId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(line => line.InventoryItem).WithMany().HasForeignKey(line => line.InventoryItemId).OnDelete(DeleteBehavior.Restrict);
        });

        // ----- InventoryItem -----
        modelBuilder.Entity<InventoryItem>(entity =>
        {
            entity.ToTable("inventory");
            entity.HasKey(i => i.Id);
            entity.Property(i => i.Quantity).HasPrecision(10, 3);
            entity.Property(i => i.MinQuantity).HasPrecision(10, 3);
            entity.Property(i => i.CostPerUnit).HasPrecision(10, 4);
            entity.Property(i => i.IsActive).HasDefaultValue(true);
            entity.HasOne(i => i.Bakery)
                  .WithMany(b => b.InventoryItems)
                  .HasForeignKey(i => i.BakeryId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ----- InventoryMovement -----
        modelBuilder.Entity<InventoryMovement>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.Property(m => m.Quantity).HasPrecision(10, 3);
            entity.Property(m => m.UnitCost).HasPrecision(10, 4);
            entity.HasOne(m => m.InventoryItem)
                  .WithMany(i => i.Movements)
                  .HasForeignKey(m => m.InventoryItemId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ----- ProductionPlan -----
        modelBuilder.Entity<ProductionPlan>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.Property(p => p.NotificationStaffIds).HasColumnType("jsonb");
            entity.Property(p => p.PlannedQty).HasPrecision(10, 3);
            entity.Property(p => p.ProducedQty).HasPrecision(10, 3);
            entity.HasOne(p => p.Bakery)
                  .WithMany(b => b.ProductionPlans)
                  .HasForeignKey(p => p.BakeryId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(p => p.Product)
                  .WithMany()
                  .HasForeignKey(p => p.ProductId)
                  .OnDelete(DeleteBehavior.Restrict);
            entity.OwnsMany(p => p.StartDeductions, deduction =>
            {
                deduction.ToTable("production_plan_deductions");
                deduction.WithOwner().HasForeignKey("ProductionPlanId");
                deduction.HasKey("ProductionPlanId", nameof(ProductionInventoryDeduction.InventoryItemId));
                deduction.Property(item => item.InventoryItemId).HasColumnName("inventory_item_id");
                deduction.Property(item => item.Quantity).HasPrecision(10, 3);
                deduction.HasOne<InventoryItem>().WithMany()
                    .HasForeignKey(item => item.InventoryItemId)
                    .OnDelete(DeleteBehavior.Restrict);
            });
        });

        // ----- FinancialTransaction -----
        modelBuilder.Entity<FinancialTransaction>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Amount).HasPrecision(10, 2);
            entity.HasOne(t => t.Bakery)
                  .WithMany()
                  .HasForeignKey(t => t.BakeryId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(t => t.Order)
                  .WithMany()
                  .HasForeignKey(t => t.OrderId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        // ----- WasteRecord -----
        modelBuilder.Entity<WasteRecord>(entity =>
        {
            entity.HasKey(w => w.Id);
            entity.Property(w => w.Quantity).HasPrecision(10, 3);
            entity.Property(w => w.EstimatedLossAmount).HasPrecision(10, 2);
            entity.HasOne(w => w.Bakery)
                  .WithMany()
                  .HasForeignKey(w => w.BakeryId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(w => w.Product)
                  .WithMany()
                  .HasForeignKey(w => w.ProductId)
                  .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(w => w.InventoryItem)
                  .WithMany()
                  .HasForeignKey(w => w.InventoryItemId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        // ----- NotificationLog -----
        modelBuilder.Entity<NotificationLog>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Recipient).HasMaxLength(50).IsRequired();
            entity.Property(s => s.Type).HasMaxLength(50);
            entity.HasIndex(s => new { s.BakeryId, s.AlertKey }).IsUnique()
                  .HasFilter("alert_key IS NOT NULL");
            entity.HasOne(s => s.Bakery)
                  .WithMany()
                  .HasForeignKey(s => s.BakeryId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AccountTier>(entity =>
        {
            entity.ToTable("account_tiers");
            entity.HasKey(plan => plan.OwnerUserId);
            entity.Property(plan => plan.Tier).HasMaxLength(50).IsRequired();
        });
    }
}
