// Services/OrderService.cs

using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public interface IOrderService
{
    Task<IEnumerable<Order>> GetByBakeryAsync(Guid bakeryId, string? status, CancellationToken ct = default);
    Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Order?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
    Task<Order> CreateAsync(Order order, IEnumerable<OrderItem> items, CancellationToken ct = default);
    Task<Order?> UpdateStatusAsync(Guid id, string status, CancellationToken ct = default);
    Task<Order?> UpdateStatusAsync(Guid bakeryId, Guid id, string status, CancellationToken ct = default);
    Task<Order?> UpdatePaymentAsync(Guid id, string paymentMethod, string paymentStatus, CancellationToken ct = default);
    Task<Order?> UpdatePaymentAsync(Guid bakeryId, Guid id, string paymentMethod, string paymentStatus, CancellationToken ct = default);
}

public class OrderService(BakeryDbContext db) : IOrderService
{
    public async Task<IEnumerable<Order>> GetByBakeryAsync(
        Guid bakeryId, string? status, CancellationToken ct = default)
    {
        var query = db.Orders
            .Include(o => o.Customer)
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .Where(o => o.BakeryId == bakeryId);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(o => o.Status == status);

        return await query.OrderByDescending(o => o.CreatedAt).ToListAsync(ct);
    }

    public async Task<Order?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.Orders
            .Include(o => o.Customer)
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task<Order?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
        => await db.Orders
            .Include(o => o.Customer)
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == id && o.BakeryId == bakeryId, ct);

    public async Task<Order> CreateAsync(
        Order order, IEnumerable<OrderItem> items, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(items);
        // Recalculate totals from the items
        var itemList = items.ToList();
        if (itemList.Count == 0 || itemList.Any(item => item is null) ||
            order.DiscountAmount < 0 || order.TaxAmount < 0)
            throw new ArgumentException("An order needs at least one item and non-negative discount and tax amounts.");

        if (!await db.Customers.AnyAsync(customer =>
                customer.Id == order.CustomerId && customer.BakeryId == order.BakeryId && customer.IsActive, ct))
            throw new ArgumentException("Customer not found in this business.");

        foreach (var item in itemList)
        {
            if (item.Quantity <= 0)
                throw new ArgumentException("Order item quantities must be greater than zero.");
            var product = await db.Products.FirstOrDefaultAsync(candidate =>
                    candidate.Id == item.ProductId && candidate.BakeryId == order.BakeryId && candidate.IsAvailable, ct)
                ?? throw new ArgumentException($"Product {item.ProductId} was not found in this business or is unavailable.");

            item.OrderId    = order.Id;
            item.UnitPrice  = product.Price;
            item.TotalPrice = product.Price * item.Quantity;
            // The client supplies foreign keys, never an EF object graph.
            item.Order = null!;
            item.Product = null!;
        }

        order.Subtotal     = itemList.Sum(i => i.TotalPrice);
        if (order.DiscountAmount > order.Subtotal)
            throw new ArgumentException("The discount cannot exceed the order subtotal.");
        order.TotalAmount  = order.Subtotal - order.DiscountAmount + order.TaxAmount;
        order.Items        = itemList;
        order.Bakery = null!;
        order.Customer = null!;

        db.Orders.Add(order);
        await db.SaveChangesAsync(ct);

        return (await GetByIdAsync(order.BakeryId, order.Id, ct))!;
    }

    public async Task<Order?> UpdateStatusAsync(Guid id, string status, CancellationToken ct = default)
        => await UpdateStatusAsyncCore(null, id, status, ct);

    public async Task<Order?> UpdateStatusAsync(Guid bakeryId, Guid id, string status, CancellationToken ct = default)
        => await UpdateStatusAsyncCore(bakeryId, id, status, ct);

    private async Task<Order?> UpdateStatusAsyncCore(Guid? bakeryId, Guid id, string status, CancellationToken ct)
    {
        var order = await db.Orders.FirstOrDefaultAsync(
            item => item.Id == id && (!bakeryId.HasValue || item.BakeryId == bakeryId), ct);
        if (order is null) return null;

        order.Status    = status;
        order.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return bakeryId.HasValue
            ? await GetByIdAsync(bakeryId.Value, id, ct)
            : await GetByIdAsync(id, ct);
    }

    public async Task<Order?> UpdatePaymentAsync(
        Guid id, string paymentMethod, string paymentStatus, CancellationToken ct = default)
        => await UpdatePaymentAsyncCore(null, id, paymentMethod, paymentStatus, ct);

    public async Task<Order?> UpdatePaymentAsync(
        Guid bakeryId, Guid id, string paymentMethod, string paymentStatus, CancellationToken ct = default)
        => await UpdatePaymentAsyncCore(bakeryId, id, paymentMethod, paymentStatus, ct);

    private async Task<Order?> UpdatePaymentAsyncCore(
        Guid? bakeryId, Guid id, string paymentMethod, string paymentStatus, CancellationToken ct)
    {
        var order = await db.Orders.FirstOrDefaultAsync(
            item => item.Id == id && (!bakeryId.HasValue || item.BakeryId == bakeryId), ct);
        if (order is null) return null;

        order.PaymentMethod  = paymentMethod;
        order.PaymentStatus  = paymentStatus;
        order.UpdatedAt      = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return bakeryId.HasValue
            ? await GetByIdAsync(bakeryId.Value, id, ct)
            : await GetByIdAsync(id, ct);
    }
}
