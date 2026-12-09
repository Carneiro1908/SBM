// Endpoints/InventoryEndpoints.cs

using SBM.BprApi.Models;
using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class InventoryEndpoints
{
    public static void MapInventoryEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/inventory")
                       .WithTags("Inventory")
                       .RequireAuthorization();

        group.MapGet("/", async (Guid businessId, bool? lowStockOnly, [Microsoft.AspNetCore.Mvc.FromServices] IInventoryService service, CancellationToken ct) =>
            Results.Ok(await service.GetByBakeryAsync(businessId, lowStockOnly ?? false, ct)))
        .WithSummary("List inventory items. Use lowStockOnly=true for stock alerts.");

        group.MapGet("/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] IInventoryService service, CancellationToken ct) =>
        {
            var item = await service.GetByIdAsync(businessId, id, ct);
            return item is null ? Results.NotFound() : Results.Ok(item);
        })
        .WithSummary("Get a single inventory item by ID.");

        group.MapPost("/", async (Guid businessId, InventoryItem item, [Microsoft.AspNetCore.Mvc.FromServices] IInventoryService service, CancellationToken ct) =>
        {
            item.BakeryId = businessId;
            var created = await service.CreateAsync(item, ct);
            return Results.Created($"/api/bpr/{businessId}/inventory/{created.Id}", created);
        })
        .WithSummary("Add a new inventory item.");

        group.MapPut("/{id:guid}", async (Guid businessId, Guid id, InventoryItem item, [Microsoft.AspNetCore.Mvc.FromServices] IInventoryService service, CancellationToken ct) =>
        {
            var updated = await service.UpdateAsync(businessId, id, item, ct);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        })
        .WithSummary("Update an inventory item.");

        group.MapDelete("/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] IInventoryService service, CancellationToken ct) =>
            await service.DeactivateAsync(businessId, id, ct) ? Results.NoContent() : Results.NotFound())
        .WithSummary("Remove an inventory item from active stock while retaining movement history.");

        // Record a stock movement (purchase, usage, adjustment, waste)
        group.MapPost("/{itemId:guid}/movements", async Task<IResult> (Guid businessId, Guid itemId, InventoryMovement movement, [Microsoft.AspNetCore.Mvc.FromServices] IInventoryService service, CancellationToken ct) =>
        {
            movement.InventoryItemId = itemId;
            try
            {
                var recorded = await service.RecordMovementAsync(businessId, itemId, movement, ct);
                return Results.Created($"/api/bpr/{businessId}/inventory/{itemId}/movements/{recorded.Id}", recorded);
            }
            catch (ArgumentException ex)
            {
                return Results.NotFound(new { error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        })
        .WithSummary("Record a stock movement (in or out).");

        group.MapGet("/{itemId:guid}/movements", async (Guid businessId, Guid itemId, [Microsoft.AspNetCore.Mvc.FromServices] IInventoryService service, CancellationToken ct) =>
            Results.Ok(await service.GetMovementsAsync(businessId, itemId, ct)))
        .WithSummary("Get movement history for an inventory item.");
    }
}
