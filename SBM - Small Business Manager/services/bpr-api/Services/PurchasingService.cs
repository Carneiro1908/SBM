using System.Data;
using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public interface IPurchasingService
{
    Task<IReadOnlyList<Supplier>> GetSuppliersAsync(Guid bakeryId, CancellationToken ct);
    Task<Supplier> CreateSupplierAsync(Guid bakeryId, SupplierInput input, CancellationToken ct);
    Task<Supplier?> UpdateSupplierAsync(Guid bakeryId, Guid id, SupplierInput input, CancellationToken ct);
    Task<bool> DeactivateSupplierAsync(Guid bakeryId, Guid id, CancellationToken ct);
    Task<IReadOnlyList<PurchaseOrder>> GetOrdersAsync(Guid bakeryId, CancellationToken ct);
    Task<PurchaseOrder> CreateOrderAsync(Guid bakeryId, CreatePurchaseOrderInput input, CancellationToken ct);
    Task<PurchaseOrder?> SetOrderStatusAsync(Guid bakeryId, Guid id, string status, CancellationToken ct);
    Task<PurchaseOrder?> ReceiveAsync(Guid bakeryId, Guid id, ReceivePurchaseOrderInput input, CancellationToken ct);
}

public sealed class PurchasingService(BakeryDbContext db) : IPurchasingService
{
    public async Task<IReadOnlyList<Supplier>> GetSuppliersAsync(Guid bakeryId, CancellationToken ct) =>
        await db.Suppliers.AsNoTracking().Where(item => item.BakeryId == bakeryId && item.IsActive).OrderBy(item => item.Name).ToListAsync(ct);

    public async Task<Supplier> CreateSupplierAsync(Guid bakeryId, SupplierInput input, CancellationToken ct)
    {
        var supplier = MakeSupplier(bakeryId, input);
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync(ct);
        return supplier;
    }

    public async Task<Supplier?> UpdateSupplierAsync(Guid bakeryId, Guid id, SupplierInput input, CancellationToken ct)
    {
        var supplier = await db.Suppliers.SingleOrDefaultAsync(item => item.BakeryId == bakeryId && item.Id == id && item.IsActive, ct);
        if (supplier is null) return null;
        var values = MakeSupplier(bakeryId, input);
        supplier.Name = values.Name; supplier.Email = values.Email; supplier.Phone = values.Phone;
        supplier.Address = values.Address; supplier.Notes = values.Notes; supplier.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return supplier;
    }

    public async Task<bool> DeactivateSupplierAsync(Guid bakeryId, Guid id, CancellationToken ct)
    {
        var supplier = await db.Suppliers.SingleOrDefaultAsync(item => item.BakeryId == bakeryId && item.Id == id && item.IsActive, ct);
        if (supplier is null) return false;
        if (await db.PurchaseOrders.AnyAsync(order => order.BakeryId == bakeryId && order.SupplierId == id &&
            (order.Status == "draft" || order.Status == "ordered" || order.Status == "partially_received"), ct))
            throw new InvalidOperationException("O fornecedor tem pedidos de compra ainda ativos.");
        supplier.IsActive = false; supplier.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IReadOnlyList<PurchaseOrder>> GetOrdersAsync(Guid bakeryId, CancellationToken ct) =>
        await db.PurchaseOrders.AsNoTracking().Include(order => order.Supplier).Include(order => order.Lines).ThenInclude(line => line.InventoryItem)
            .Where(order => order.BakeryId == bakeryId).OrderByDescending(order => order.CreatedAt).ToListAsync(ct);

    public async Task<PurchaseOrder> CreateOrderAsync(Guid bakeryId, CreatePurchaseOrderInput input, CancellationToken ct)
    {
        if (input.Lines is null || input.Lines.Count is < 1 or > 100 || input.Lines.Any(line => line.OrderedQuantity <= 0 || line.OrderedQuantity > 1_000_000 || line.UnitCost < 0 || line.UnitCost > 1_000_000) ||
            input.Lines.Select(line => line.InventoryItemId).Distinct().Count() != input.Lines.Count)
            throw new ArgumentException("O pedido deve conter entre 1 e 100 artigos distintos, com quantidades e preços válidos.");
        if (!await db.Suppliers.AnyAsync(supplier => supplier.Id == input.SupplierId && supplier.BakeryId == bakeryId && supplier.IsActive, ct))
            throw new ArgumentException("Selecione um fornecedor ativo deste negócio.");
        var ids = input.Lines.Select(line => line.InventoryItemId).ToArray();
        var inventory = await db.InventoryItems.Where(item => item.BakeryId == bakeryId && item.IsActive && ids.Contains(item.Id)).ToListAsync(ct);
        if (inventory.Count != ids.Length) throw new ArgumentException("Um ou mais artigos não pertencem ao stock ativo deste negócio.");

        var order = new PurchaseOrder {
            BakeryId = bakeryId, SupplierId = input.SupplierId, Status = "draft",
            ExpectedAt = input.ExpectedAt?.ToUniversalTime(), Notes = Normalize(input.Notes, 1000),
            Lines = input.Lines.Select(line => new PurchaseOrderLine { InventoryItemId = line.InventoryItemId, OrderedQuantity = line.OrderedQuantity, UnitCost = line.UnitCost }).ToList()
        };
        db.PurchaseOrders.Add(order);
        await db.SaveChangesAsync(ct);
        return await GetOrderAsync(bakeryId, order.Id, ct) ?? order;
    }

    public async Task<PurchaseOrder?> SetOrderStatusAsync(Guid bakeryId, Guid id, string status, CancellationToken ct)
    {
        if (status is not ("draft" or "ordered" or "cancelled")) throw new ArgumentException("Estado de compra inválido.");
        var order = await db.PurchaseOrders.SingleOrDefaultAsync(item => item.BakeryId == bakeryId && item.Id == id, ct);
        if (order is null) return null;
        if (order.Status is "received" or "cancelled" || status == "draft" && order.OrderedAt.HasValue)
            throw new InvalidOperationException("Este pedido já não permite essa alteração de estado.");
        if (status == "ordered") order.OrderedAt ??= DateTime.UtcNow;
        order.Status = status;
        await db.SaveChangesAsync(ct);
        return await GetOrderAsync(bakeryId, id, ct);
    }

    public async Task<PurchaseOrder?> ReceiveAsync(Guid bakeryId, Guid id, ReceivePurchaseOrderInput input, CancellationToken ct)
    {
        if (input.Lines is null || input.Lines.Count is < 1 or > 100 || input.Lines.Any(line => line.Quantity <= 0 || line.Quantity > 1_000_000) ||
            input.Lines.Select(line => line.LineId).Distinct().Count() != input.Lines.Count)
            throw new ArgumentException("Indique quantidades positivas para as linhas a receber.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var order = await db.PurchaseOrders.Include(item => item.Lines).ThenInclude(line => line.InventoryItem)
            .SingleOrDefaultAsync(item => item.BakeryId == bakeryId && item.Id == id, ct);
        if (order is null) return null;
        if (order.Status is not ("ordered" or "partially_received")) throw new InvalidOperationException("Só é possível receber um pedido já enviado ao fornecedor.");
        var now = DateTime.UtcNow;
        foreach (var received in input.Lines)
        {
            var line = order.Lines.SingleOrDefault(item => item.Id == received.LineId);
            if (line is null || line.ReceivedQuantity + received.Quantity > line.OrderedQuantity)
                throw new ArgumentException("A quantidade recebida excede a quantidade pendente da linha.");
            var inventory = line.InventoryItem;
            if (!inventory.IsActive) throw new InvalidOperationException($"O artigo {inventory.Name} já não está ativo no stock.");
            line.ReceivedQuantity += received.Quantity;
            inventory.Quantity += received.Quantity;
            inventory.CostPerUnit = line.UnitCost;
            inventory.SupplierName = order.Supplier?.Name ?? (await db.Suppliers.Where(item => item.Id == order.SupplierId).Select(item => item.Name).SingleAsync(ct));
            inventory.UpdatedAt = now;
            db.InventoryMovements.Add(new InventoryMovement {
                InventoryItemId = inventory.Id, MovementType = "purchase", Quantity = received.Quantity, UnitCost = line.UnitCost,
                Reference = $"PO-{order.Id:N}", Notes = Normalize(input.Notes, 1000) ?? "Receção de pedido de compra", CreatedAt = now
            });
        }
        order.LastReceivedAt = now;
        order.Status = order.Lines.All(line => line.ReceivedQuantity == line.OrderedQuantity) ? "received" : "partially_received";
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetOrderAsync(bakeryId, id, ct);
    }

    private Task<PurchaseOrder?> GetOrderAsync(Guid bakeryId, Guid id, CancellationToken ct) => db.PurchaseOrders.AsNoTracking()
        .Include(order => order.Supplier).Include(order => order.Lines).ThenInclude(line => line.InventoryItem)
        .SingleOrDefaultAsync(order => order.BakeryId == bakeryId && order.Id == id, ct);

    private static Supplier MakeSupplier(Guid bakeryId, SupplierInput input)
    {
        var name = input.Name?.Trim() ?? "";
        if (name.Length is < 1 or > 160 || input.Email?.Length > 254 || input.Phone?.Length > 50 || input.Address?.Length > 500 || input.Notes?.Length > 1000)
            throw new ArgumentException("Os dados do fornecedor são inválidos.");
        return new Supplier { BakeryId = bakeryId, Name = name, Email = Normalize(input.Email, 254), Phone = Normalize(input.Phone, 50), Address = Normalize(input.Address, 500), Notes = Normalize(input.Notes, 1000) };
    }

    private static string? Normalize(string? value, int max) => string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(value.Trim().Length, max)];
}

public sealed record SupplierInput(string Name, string? Email = null, string? Phone = null, string? Address = null, string? Notes = null);
public sealed record CreatePurchaseOrderLineInput(Guid InventoryItemId, decimal OrderedQuantity, decimal UnitCost);
public sealed record CreatePurchaseOrderInput(Guid SupplierId, List<CreatePurchaseOrderLineInput> Lines, DateTime? ExpectedAt = null, string? Notes = null);
public sealed record ReceivePurchaseOrderLineInput(Guid LineId, decimal Quantity);
public sealed record ReceivePurchaseOrderInput(List<ReceivePurchaseOrderLineInput> Lines, string? Notes = null);
