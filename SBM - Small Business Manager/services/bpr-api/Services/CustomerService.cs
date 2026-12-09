// Services/CustomerService.cs

using Microsoft.EntityFrameworkCore;
using Npgsql;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public interface ICustomerService
{
    Task<IEnumerable<Customer>> GetByBakeryAsync(Guid bakeryId, string? search, CancellationToken ct = default);
    Task<Customer?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Customer?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
    Task<Customer> CreateAsync(Customer customer, CancellationToken ct = default);
    Task<Customer?> UpdateAsync(Guid id, Customer updated, CancellationToken ct = default);
    Task<Customer?> UpdateAsync(Guid bakeryId, Guid id, Customer updated, CancellationToken ct = default);
    Task<bool> DeactivateAsync(Guid id, CancellationToken ct = default);
    Task<bool> DeactivateAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
}

public class CustomerService(BakeryDbContext db) : ICustomerService
{
    public async Task<IEnumerable<Customer>> GetByBakeryAsync(
        Guid bakeryId, string? search, CancellationToken ct = default)
    {
        var query = db.Customers
            .Include(c => c.LoyaltyAccount)
            .Where(c => c.BakeryId == bakeryId && c.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.ToLower();
            query = query.Where(c =>
                c.FullName.ToLower().Contains(term) ||
                (c.Email != null && c.Email.ToLower().Contains(term)) ||
                (c.Phone != null && c.Phone.Contains(term)));
        }

        return await query.OrderBy(c => c.FullName).ToListAsync(ct);
    }

    public async Task<Customer?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.Customers
            .Include(c => c.LoyaltyAccount)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<Customer?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
        => await db.Customers.Include(c => c.LoyaltyAccount)
            .FirstOrDefaultAsync(customer => customer.Id == id && customer.BakeryId == bakeryId, ct);

    public async Task<Customer> CreateAsync(Customer customer, CancellationToken ct = default)
    {
        var existing = await db.Customers.Include(c => c.LoyaltyAccount)
            .FirstOrDefaultAsync(c => c.Id == customer.Id, ct);
        if (existing is not null)
        {
            if (existing.BakeryId == customer.BakeryId) return existing;
            throw new SBM.BprApi.Middleware.DomainConflictException("O identificador do cliente já está associado a outro negócio.");
        }

        if (customer.Email is not null && await db.Customers.AnyAsync(
            c => c.BakeryId == customer.BakeryId && c.Email == customer.Email, ct))
            throw new SBM.BprApi.Middleware.DomainConflictException("Já existe um cliente com este endereço de email.");

        // Auto-create a loyalty account for every new customer
        customer.LoyaltyAccount = new LoyaltyAccount
        {
            CustomerId = customer.Id,
            BakeryId   = customer.BakeryId
        };

        db.Customers.Add(customer);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new SBM.BprApi.Middleware.DomainConflictException("Já existe um cliente com este email ou identificador neste negócio.", ex);
        }
        return customer;
    }

    public async Task<Customer?> UpdateAsync(Guid id, Customer updated, CancellationToken ct = default)
        => await UpdateAsyncCore(null, id, updated, ct);

    public async Task<Customer?> UpdateAsync(Guid bakeryId, Guid id, Customer updated, CancellationToken ct = default)
        => await UpdateAsyncCore(bakeryId, id, updated, ct);

    private async Task<Customer?> UpdateAsyncCore(Guid? bakeryId, Guid id, Customer updated, CancellationToken ct)
    {
        var existing = await db.Customers.FirstOrDefaultAsync(
            customer => customer.Id == id && (!bakeryId.HasValue || customer.BakeryId == bakeryId), ct);
        if (existing is null) return null;

        if (updated.Email is not null && await db.Customers.AnyAsync(customer =>
                customer.Id != id && customer.BakeryId == existing.BakeryId && customer.Email == updated.Email, ct))
            throw new SBM.BprApi.Middleware.DomainConflictException("Já existe um cliente com este endereço de email.");

        existing.FullName  = updated.FullName;
        existing.Email     = updated.Email;
        existing.Phone     = updated.Phone;
        existing.Notes     = updated.Notes;
        existing.UpdatedAt = DateTime.UtcNow;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
               { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new SBM.BprApi.Middleware.DomainConflictException("Já existe um cliente com este email ou identificador neste negócio.", ex);
        }
        return existing;
    }

    public async Task<bool> DeactivateAsync(Guid id, CancellationToken ct = default)
        => await DeactivateAsyncCore(null, id, ct);

    public async Task<bool> DeactivateAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
        => await DeactivateAsyncCore(bakeryId, id, ct);

    private async Task<bool> DeactivateAsyncCore(Guid? bakeryId, Guid id, CancellationToken ct)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(
            item => item.Id == id && (!bakeryId.HasValue || item.BakeryId == bakeryId), ct);
        if (customer is null) return false;

        customer.IsActive  = false;
        customer.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }
}
