// Services/ProductService.cs

using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public interface IProductService
{
    Task<IEnumerable<Product>> GetByBakeryAsync(Guid bakeryId, bool availableOnly = false, CancellationToken ct = default);
    Task<Product?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Product?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
    Task<Product> CreateAsync(Product product, CancellationToken ct = default);
    Task<Product?> UpdateAsync(Guid id, Product updated, CancellationToken ct = default);
    Task<Product?> UpdateAsync(Guid bakeryId, Guid id, Product updated, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
    Task<IEnumerable<ProductCategory>> GetCategoriesAsync(Guid bakeryId, CancellationToken ct = default);
    Task<ProductCategory> CreateCategoryAsync(ProductCategory category, CancellationToken ct = default);
    Task<ProductCategory?> UpdateCategoryAsync(Guid bakeryId, Guid id, ProductCategory updated, CancellationToken ct = default);
    Task<bool> DeleteCategoryAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
}

public class ProductService(BakeryDbContext db) : IProductService
{
    public async Task<IEnumerable<Product>> GetByBakeryAsync(
        Guid bakeryId, bool availableOnly = false, CancellationToken ct = default)
    {
        var query = db.Products
            .Include(p => p.Category)
            .Where(p => p.BakeryId == bakeryId);

        if (availableOnly)
            query = query.Where(p => p.IsAvailable);

        return await query.OrderBy(p => p.SortOrder).ThenBy(p => p.Name).ToListAsync(ct);
    }

    public async Task<Product?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.Products.Include(p => p.Category).FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<Product?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
        => await db.Products.Include(p => p.Category)
            .FirstOrDefaultAsync(p => p.Id == id && p.BakeryId == bakeryId, ct);

    public async Task<Product> CreateAsync(Product product, CancellationToken ct = default)
    {
        Validate(product);
        if (product.CategoryId.HasValue && !await db.ProductCategories.AnyAsync(category =>
                category.Id == product.CategoryId && category.BakeryId == product.BakeryId && category.IsActive, ct))
            throw new ArgumentException("A categoria não pertence a este negócio.");

        product.Bakery = null!;
        product.Category = null;
        product.OrderItems = [];
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);
        return await GetByIdAsync(product.BakeryId, product.Id, ct) ?? product;
    }

    public async Task<Product?> UpdateAsync(Guid id, Product updated, CancellationToken ct = default)
        => await UpdateAsyncCore(null, id, updated, ct);

    public async Task<Product?> UpdateAsync(Guid bakeryId, Guid id, Product updated, CancellationToken ct = default)
        => await UpdateAsyncCore(bakeryId, id, updated, ct);

    private async Task<Product?> UpdateAsyncCore(Guid? bakeryId, Guid id, Product updated, CancellationToken ct)
    {
        Validate(updated);
        var existing = await db.Products.FirstOrDefaultAsync(
            product => product.Id == id && (!bakeryId.HasValue || product.BakeryId == bakeryId), ct);
        if (existing is null) return null;

        if (updated.CategoryId.HasValue && !await db.ProductCategories.AnyAsync(category =>
                category.Id == updated.CategoryId && category.BakeryId == existing.BakeryId && category.IsActive, ct))
            throw new ArgumentException("A categoria não pertence a este negócio.");

        existing.Name            = updated.Name;
        existing.Description     = updated.Description;
        existing.Price           = updated.Price;
        existing.CostPrice       = updated.CostPrice;
        existing.CategoryId      = updated.CategoryId;
        existing.Sku             = updated.Sku;
        existing.Unit            = updated.Unit;
        existing.ShelfLifeDays   = updated.ShelfLifeDays;
        existing.IsAvailable     = updated.IsAvailable;
        existing.IsFeatured      = updated.IsFeatured;
        existing.NutritionInfo   = updated.NutritionInfo;
        existing.ContainsGluten  = updated.ContainsGluten;
        existing.ContainsLactose = updated.ContainsLactose;
        existing.ContainsEggs    = updated.ContainsEggs;
        existing.ContainsNuts    = updated.ContainsNuts;
        existing.IsVegan         = updated.IsVegan;
        existing.SortOrder       = updated.SortOrder;
        existing.UpdatedAt       = DateTime.UtcNow;

        await db.SaveChangesAsync(ct);
        return existing;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
        => await DeleteAsyncCore(null, id, ct);

    public async Task<bool> DeleteAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
        => await DeleteAsyncCore(bakeryId, id, ct);

    private async Task<bool> DeleteAsyncCore(Guid? bakeryId, Guid id, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(
            item => item.Id == id && (!bakeryId.HasValue || item.BakeryId == bakeryId), ct);
        if (product is null) return false;

        // Keep completed order lines intact, while clearing their product reference.
        await db.ProductionPlans.Where(plan => plan.BakeryId == product.BakeryId && plan.ProductId == product.Id)
            .ExecuteDeleteAsync(ct);
        db.Products.Remove(product);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IEnumerable<ProductCategory>> GetCategoriesAsync(Guid bakeryId, CancellationToken ct = default)
        => await db.ProductCategories
            .Where(c => c.BakeryId == bakeryId && c.IsActive)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .ToListAsync(ct);

    public async Task<ProductCategory> CreateCategoryAsync(ProductCategory category, CancellationToken ct = default)
    {
        ValidateCategoryName(category.Name);
        category.Name = category.Name.Trim();
        category.Bakery = null!;
        category.Products = [];
        db.ProductCategories.Add(category);
        await db.SaveChangesAsync(ct);
        return category;
    }

    public async Task<ProductCategory?> UpdateCategoryAsync(Guid bakeryId, Guid id, ProductCategory updated, CancellationToken ct = default)
    {
        ValidateCategoryName(updated.Name);
        var category = await db.ProductCategories.FirstOrDefaultAsync(item =>
            item.Id == id && item.BakeryId == bakeryId && item.IsActive, ct);
        if (category is null) return null;
        category.Name = updated.Name.Trim();
        category.Description = updated.Description;
        category.SortOrder = updated.SortOrder;
        category.Icon = updated.Icon;
        await db.SaveChangesAsync(ct);
        return category;
    }

    public async Task<bool> DeleteCategoryAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
    {
        var category = await db.ProductCategories.FirstOrDefaultAsync(item =>
            item.Id == id && item.BakeryId == bakeryId && item.IsActive, ct);
        if (category is null) return false;
        var products = await db.Products.Where(product => product.BakeryId == bakeryId && product.CategoryId == id).ToListAsync(ct);
        foreach (var product in products) product.CategoryId = null;
        category.IsActive = false;
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static void ValidateCategoryName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
            throw new ArgumentException("O nome da categoria é obrigatório e deve ter no máximo 100 caracteres.");
    }

    private static void Validate(Product product)
    {
        if (string.IsNullOrWhiteSpace(product.Name) || product.Name.Trim().Length > 255 ||
            string.IsNullOrWhiteSpace(product.Unit) || product.Unit.Length > 20 ||
            product.Price is < 0 or > 99_999_999.99m ||
            product.CostPrice is < 0 or > 99_999_999.99m ||
            product.ShelfLifeDays is < 1 or > 3650 ||
            product.Sku?.Length > 100)
            throw new ArgumentException("Os dados do produto são inválidos.");
    }
}
