// Data/AuthDbContext.cs
// Entity Framework Core database context for the authentication database.

using Microsoft.EntityFrameworkCore;
using SBM.AuthApi.Models;

namespace SBM.AuthApi.Data;

public class AuthDbContext(DbContextOptions<AuthDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<BusinessType> BusinessTypes => Set<BusinessType>();
    public DbSet<UserBusinessAccess> UserBusinessAccesses => Set<UserBusinessAccess>();
    public DbSet<AccountTierDefinition> AccountTierDefinitions => Set<AccountTierDefinition>();
    public DbSet<BillingPayment> BillingPayments => Set<BillingPayment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ----- User -----
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Email).HasMaxLength(255).IsRequired();
            entity.Property(u => u.FullName).HasMaxLength(255).IsRequired();
            entity.Property(u => u.PasswordHash).IsRequired();
            entity.Property(u => u.UseAuthenticator).HasDefaultValue(false);
            entity.Property(u => u.IsPlatformAdmin).HasDefaultValue(false);
            entity.Property(u => u.AccountTier).HasMaxLength(50).HasDefaultValue("basic").IsRequired();
            entity.Property(u => u.BillingPlan).HasMaxLength(20).HasDefaultValue("monthly").IsRequired();
        });

        modelBuilder.Entity<BillingPayment>(entity =>
        {
            entity.ToTable("billing_payments");
            entity.HasKey(payment => payment.Id);
            entity.Property(payment => payment.Amount).HasPrecision(10, 2);
            entity.Property(payment => payment.Reference).HasMaxLength(255);
            entity.HasIndex(payment => new { payment.UserId, payment.PaidAt });
            entity.HasOne(payment => payment.User).WithMany(user => user.BillingPayments)
                .HasForeignKey(payment => payment.UserId).OnDelete(DeleteBehavior.Cascade);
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

        // ----- RefreshToken -----
        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(t => t.Id);
            // Keep the existing column name for an in-place migration of current databases.
            entity.Property(t => t.TokenHash).HasColumnName("token").HasMaxLength(64).IsRequired();
            entity.HasIndex(t => t.TokenHash).IsUnique();
            entity.HasOne(t => t.User)
                  .WithMany(u => u.RefreshTokens)
                  .HasForeignKey(t => t.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ----- Role -----
        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.HasIndex(r => r.Name).IsUnique();
            entity.Property(r => r.Name).HasMaxLength(50).IsRequired();
        });

        // Seed default roles
        modelBuilder.Entity<Role>().HasData(
            new Role { Id = 1, Name = "admin",    Description = "Platform administrator" },
            new Role { Id = 2, Name = "owner",    Description = "Business owner" },
            new Role { Id = 3, Name = "employee", Description = "Business employee" }
        );

        // ----- BusinessType -----
        modelBuilder.Entity<BusinessType>(entity =>
        {
            entity.HasKey(b => b.Id);
            entity.HasIndex(b => b.Slug).IsUnique();
            entity.Property(b => b.Slug).HasMaxLength(50).IsRequired();
            entity.Property(b => b.Name).HasMaxLength(100).IsRequired();
        });

        // Seed default business types
        modelBuilder.Entity<BusinessType>().HasData(
            new BusinessType { Id = 1, Slug = "bakery",     Name = "Padarias, Pastelarias e Restaurantes",          Icon = "bakery-icon",   ApiBaseUrl = "http://bpr-api:8080",        IsActive = true, CreatedAt = DateTime.UtcNow },
            new BusinessType { Id = 2, Slug = "barbershop", Name = "Barbershop",   Icon = "scissors-icon", ApiBaseUrl = "http://barbershop-api:8082",  IsActive = false, CreatedAt = DateTime.UtcNow },
            new BusinessType { Id = 3, Slug = "salon",      Name = "Beauty Salon", Icon = "salon-icon",    ApiBaseUrl = "http://salon-api:8083",       IsActive = false, CreatedAt = DateTime.UtcNow },
            new BusinessType { Id = 4, Slug = "grocery",    Name = "Grocery",      Icon = "grocery-icon",  ApiBaseUrl = "http://grocery-api:8084",     IsActive = false, CreatedAt = DateTime.UtcNow },
            new BusinessType { Id = 5, Slug = "pastry",     Name = "Pastelaria & Confeitaria (legado)", Icon = "cake-icon", ApiBaseUrl = "http://bpr-api:8080", IsActive = false, CreatedAt = DateTime.UtcNow }
        );

        // ----- UserBusinessAccess -----
        modelBuilder.Entity<UserBusinessAccess>(entity =>
        {
            entity.ToTable("user_business_accesses");
            entity.HasKey(a => a.Id);
            entity.HasOne(a => a.User)
                  .WithMany(u => u.BusinessAccesses)
                  .HasForeignKey(a => a.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(a => a.BusinessType)
                  .WithMany(b => b.UserAccesses)
                  .HasForeignKey(a => a.BusinessTypeId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(a => a.Role)
                  .WithMany(r => r.UserAccesses)
                  .HasForeignKey(a => a.RoleId)
                  .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
