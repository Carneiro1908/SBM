// Models/Product.cs and Models/ProductCategory.cs

using System.Text.Json;

namespace SBM.BprApi.Models;

public class ProductCategory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; } = 0;
    public string? Icon { get; set; }
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public Bakery Bakery { get; set; } = null!;
    public ICollection<Product> Products { get; set; } = [];
}

public class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public Guid? CategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public decimal? CostPrice { get; set; }
    public string? ImageUrl { get; set; }
    public string? Sku { get; set; }
    public string Unit { get; set; } = "unit";   // unit, kg, slice
    public bool IsAvailable { get; set; } = true;
    public bool IsFeatured { get; set; } = false;
    public JsonDocument? NutritionInfo { get; set; }

    // Allergen information
    public bool ContainsGluten { get; set; } = false;
    public bool ContainsLactose { get; set; } = false;
    public bool ContainsEggs { get; set; } = false;
    public bool ContainsNuts { get; set; } = false;
    public bool IsVegan { get; set; } = false;

    // Shelf-life management
    public int? ShelfLifeDays { get; set; }

    public int SortOrder { get; set; } = 0;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Bakery Bakery { get; set; } = null!;
    public ProductCategory? Category { get; set; }
    public ICollection<OrderItem> OrderItems { get; set; } = [];
    public ICollection<RecipeIngredient> RecipeIngredients { get; set; } = [];
}
