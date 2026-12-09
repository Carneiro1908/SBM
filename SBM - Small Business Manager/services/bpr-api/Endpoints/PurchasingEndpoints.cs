using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class PurchasingEndpoints
{
    public static void MapPurchasingEndpoints(this WebApplication app)
    {
        var suppliers = app.MapGroup("/api/bpr/{businessId:guid}/suppliers").WithTags("Purchasing").RequireAuthorization();
        suppliers.MapGet("/", async (Guid businessId, IPurchasingService service, CancellationToken ct) => Results.Ok(await service.GetSuppliersAsync(businessId, ct)));
        suppliers.MapPost("/", async Task<IResult> (Guid businessId, SupplierInput input, IPurchasingService service, CancellationToken ct) => {
            try { var supplier = await service.CreateSupplierAsync(businessId, input, ct); return Results.Created($"/api/bpr/{businessId}/suppliers/{supplier.Id}", supplier); }
            catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
        });
        suppliers.MapPut("/{id:guid}", async Task<IResult> (Guid businessId, Guid id, SupplierInput input, IPurchasingService service, CancellationToken ct) => {
            try { var supplier = await service.UpdateSupplierAsync(businessId, id, input, ct); return supplier is null ? Results.NotFound() : Results.Ok(supplier); }
            catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
        });
        suppliers.MapDelete("/{id:guid}", async Task<IResult> (Guid businessId, Guid id, IPurchasingService service, CancellationToken ct) => {
            try { return await service.DeactivateSupplierAsync(businessId, id, ct) ? Results.NoContent() : Results.NotFound(); }
            catch (InvalidOperationException exception) { return Results.Conflict(new { error = exception.Message }); }
        });

        var orders = app.MapGroup("/api/bpr/{businessId:guid}/purchase-orders").WithTags("Purchasing").RequireAuthorization();
        orders.MapGet("/", async (Guid businessId, IPurchasingService service, CancellationToken ct) => Results.Ok(await service.GetOrdersAsync(businessId, ct)));
        orders.MapPost("/", async Task<IResult> (Guid businessId, CreatePurchaseOrderInput input, IPurchasingService service, CancellationToken ct) => {
            try { var order = await service.CreateOrderAsync(businessId, input, ct); return Results.Created($"/api/bpr/{businessId}/purchase-orders/{order.Id}", order); }
            catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
        });
        orders.MapPatch("/{id:guid}/status", async Task<IResult> (Guid businessId, Guid id, PurchaseOrderStatusInput input, IPurchasingService service, CancellationToken ct) => {
            try { var order = await service.SetOrderStatusAsync(businessId, id, input.Status, ct); return order is null ? Results.NotFound() : Results.Ok(order); }
            catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
            catch (InvalidOperationException exception) { return Results.Conflict(new { error = exception.Message }); }
        });
        orders.MapPost("/{id:guid}/receive", async Task<IResult> (Guid businessId, Guid id, ReceivePurchaseOrderInput input, IPurchasingService service, CancellationToken ct) => {
            try { var order = await service.ReceiveAsync(businessId, id, input, ct); return order is null ? Results.NotFound() : Results.Ok(order); }
            catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
            catch (InvalidOperationException exception) { return Results.Conflict(new { error = exception.Message }); }
        });
    }
}

public sealed record PurchaseOrderStatusInput(string Status);
