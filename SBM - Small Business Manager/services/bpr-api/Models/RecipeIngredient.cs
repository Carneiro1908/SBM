namespace SBM.BprApi.Models;

public class RecipeIngredient
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Guid InventoryItemId { get; set; }
    public decimal QuantityPerUnit { get; set; }
    public Product Product { get; set; } = null!;
    public InventoryItem InventoryItem { get; set; } = null!;
}

public sealed record RecipeIngredientRequest(Guid InventoryItemId, decimal QuantityPerUnit);
public sealed record RecipeIngredientResponse(Guid InventoryItemId, string Name, string Unit, decimal QuantityPerUnit, decimal StockQuantity);
