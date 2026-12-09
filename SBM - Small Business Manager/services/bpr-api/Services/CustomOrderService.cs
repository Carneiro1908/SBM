using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public interface ICustomOrderService
{
    Task<IReadOnlyList<CustomOrder>> GetAsync(Guid bakeryId, CancellationToken ct);
    Task<CustomOrder> CreateAsync(Guid bakeryId, CreateCustomOrderInput input, CancellationToken ct);
    Task<CustomOrder?> SetStatusAsync(Guid bakeryId, Guid id, string status, CancellationToken ct);
}

public sealed class CustomOrderService(BakeryDbContext db) : ICustomOrderService
{
    private static readonly HashSet<string> Statuses = ["awaiting_approval", "approved", "in_production", "ready", "delivered", "cancelled"];

    public async Task<IReadOnlyList<CustomOrder>> GetAsync(Guid bakeryId, CancellationToken ct)
    {
        await EnsurePastryAsync(bakeryId, ct);
        return await db.CustomOrders.AsNoTracking().Include(order => order.Customer)
            .Where(order => order.BakeryId == bakeryId).OrderBy(order => order.PickupAt).ToListAsync(ct);
    }

    public async Task<CustomOrder> CreateAsync(Guid bakeryId, CreateCustomOrderInput input, CancellationToken ct)
    {
        await EnsurePastryAsync(bakeryId, ct);
        var size = input.Size?.Trim() ?? "";
        var flavor = input.Flavor?.Trim() ?? "";
        var decoration = input.Decoration?.Trim() ?? "";
        var filling = string.IsNullOrWhiteSpace(input.Filling) ? null : input.Filling.Trim();
        if (size.Length is < 1 or > 80 || input.PortionCount is < 1 or > 500 || flavor.Length is < 1 or > 160 ||
            filling?.Length > 160 || decoration.Length is < 1 or > 2000 || input.DepositAmount < 0 ||
            input.DepositPaid < 0 || input.DepositPaid > input.DepositAmount || input.PickupAt < DateTime.UtcNow.AddHours(-1))
            throw new ArgumentException("Verifique o tamanho, porções, sabores, decoração, data e sinal.");
        if (input.ReferenceImageDataUrl is { Length: > 2_800_000 } ||
            input.ReferenceImageDataUrl is not null && !IsAllowedImage(input.ReferenceImageDataUrl))
            throw new ArgumentException("A imagem de referência deve ser PNG, JPEG ou WebP e ter até 2 MB.");
        if (!await db.Customers.AnyAsync(customer => customer.Id == input.CustomerId && customer.BakeryId == bakeryId && customer.IsActive, ct))
            throw new ArgumentException("Selecione um cliente ativo deste negócio.");

        var order = new CustomOrder {
            BakeryId = bakeryId, CustomerId = input.CustomerId, Size = size, PortionCount = input.PortionCount,
            Flavor = flavor, Filling = filling, Decoration = decoration, ReferenceImageDataUrl = input.ReferenceImageDataUrl,
            PickupAt = DateTime.SpecifyKind(input.PickupAt, DateTimeKind.Utc).ToUniversalTime(),
            DepositAmount = input.DepositAmount, DepositPaid = input.DepositPaid, Status = "awaiting_approval"
        };
        db.CustomOrders.Add(order);
        await db.SaveChangesAsync(ct);
        return (await db.CustomOrders.AsNoTracking().Include(item => item.Customer).SingleAsync(item => item.Id == order.Id, ct));
    }

    public async Task<CustomOrder?> SetStatusAsync(Guid bakeryId, Guid id, string status, CancellationToken ct)
    {
        await EnsurePastryAsync(bakeryId, ct);
        if (!Statuses.Contains(status)) throw new ArgumentException("Estado de encomenda personalizada inválido.");
        var order = await db.CustomOrders.Include(item => item.Customer).SingleOrDefaultAsync(item => item.BakeryId == bakeryId && item.Id == id, ct);
        if (order is null) return null;
        order.Status = status;
        order.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return order;
    }

    private async Task EnsurePastryAsync(Guid bakeryId, CancellationToken ct)
    {
        if (!await db.Bakeries.AnyAsync(bakery => bakery.Id == bakeryId && bakery.BusinessTypeSlug == "pastry" && bakery.IsActive, ct))
            throw new ArgumentException("As encomendas personalizadas estão disponíveis apenas para pastelarias ativas.");
    }

    private static bool IsAllowedImage(string value) =>
        value.StartsWith("data:image/png;base64,", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("data:image/jpeg;base64,", StringComparison.OrdinalIgnoreCase) ||
        value.StartsWith("data:image/webp;base64,", StringComparison.OrdinalIgnoreCase);
}

public sealed record CreateCustomOrderInput(Guid CustomerId, string Size, int PortionCount, string Flavor,
    string? Filling, string Decoration, DateTime PickupAt, decimal DepositAmount, decimal DepositPaid = 0,
    string? ReferenceImageDataUrl = null);
