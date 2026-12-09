using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public interface IRecipeService
{
    Task<IReadOnlyList<RecipeIngredientResponse>?> GetAsync(Guid bakeryId, Guid productId, CancellationToken ct);
    Task<IReadOnlyList<RecipeIngredientResponse>?> SaveAsync(Guid bakeryId, Guid productId, IReadOnlyCollection<RecipeIngredientRequest> items, CancellationToken ct);
}

public sealed class RecipeService(BakeryDbContext db) : IRecipeService
{
    public async Task<IReadOnlyList<RecipeIngredientResponse>?> GetAsync(Guid bakeryId, Guid productId, CancellationToken ct)
    {
        if (!await db.Products.AnyAsync(p => p.Id == productId && p.BakeryId == bakeryId, ct)) return null;
        return await db.RecipeIngredients.AsNoTracking()
            .Where(r => r.ProductId == productId)
            .OrderBy(r => r.InventoryItem.Name)
            .Select(r => new RecipeIngredientResponse(r.InventoryItemId, r.InventoryItem.Name,
                r.InventoryItem.Unit, r.QuantityPerUnit, r.InventoryItem.Quantity)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<RecipeIngredientResponse>?> SaveAsync(Guid bakeryId, Guid productId,
        IReadOnlyCollection<RecipeIngredientRequest> items, CancellationToken ct)
    {
        if (items is null || items.Any(i => i.InventoryItemId == Guid.Empty || i.QuantityPerUnit <= 0) ||
            items.Select(i => i.InventoryItemId).Distinct().Count() != items.Count)
            throw new ArgumentException("Indique insumos únicos e quantidades por unidade maiores que zero.");
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var product = await db.Products.SingleOrDefaultAsync(p => p.Id == productId && p.BakeryId == bakeryId, ct);
        if (product is null) return null;
        var ids = items.Select(i => i.InventoryItemId).ToArray();
        if (await db.InventoryItems.CountAsync(i => i.BakeryId == bakeryId && i.IsActive && ids.Contains(i.Id), ct) != ids.Length)
            throw new ArgumentException("A ficha técnica só pode usar insumos ativos do stock deste negócio.");
        var existing = await db.RecipeIngredients.Where(i => i.ProductId == productId).ToListAsync(ct);
        db.RecipeIngredients.RemoveRange(existing);
        db.RecipeIngredients.AddRange(items.Select(i => new RecipeIngredient
        { ProductId = productId, InventoryItemId = i.InventoryItemId, QuantityPerUnit = i.QuantityPerUnit }));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return await GetAsync(bakeryId, productId, ct);
    }
}
