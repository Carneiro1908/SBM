// Endpoints/OrderEndpoints.cs

using SBM.BprApi.Models;
using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class OrderEndpoints
{
    public static void MapOrderEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/orders")
                       .WithTags("Orders")
                       .RequireAuthorization();

        group.MapGet("/", async (Guid businessId, string? status, [Microsoft.AspNetCore.Mvc.FromServices] IOrderService service, CancellationToken ct) =>
            Results.Ok(await service.GetByBakeryAsync(businessId, status, ct)))
        .WithSummary("List orders for a bakery, optionally filtered by status.");

        group.MapGet("/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] IOrderService service, CancellationToken ct) =>
        {
            var order = await service.GetByIdAsync(businessId, id, ct);
            return order is null ? Results.NotFound() : Results.Ok(order);
        })
        .WithSummary("Get a single order by ID.");

        group.MapPost("/", async Task<IResult> (Guid businessId, CreateOrderRequest request, [Microsoft.AspNetCore.Mvc.FromServices] IOrderService service, CancellationToken ct) =>
        {
            if (request.Order is null || request.Items is null)
                return Results.BadRequest(new { error = "A encomenda e as linhas são obrigatórias." });
            request.Order.BakeryId = businessId;
            try
            {
                var created = await service.CreateAsync(request.Order, request.Items, ct);
                return Results.Created($"/api/bpr/{businessId}/orders/{created.Id}", created);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .WithSummary("Create a new order.");

        group.MapPatch("/{id:guid}/status", async (Guid businessId, Guid id, UpdateOrderStatusRequest request, [Microsoft.AspNetCore.Mvc.FromServices] IOrderService service, CancellationToken ct) =>
        {
            if (request.Status is not ("pending" or "confirmed" or "preparing" or "ready" or "delivered" or "cancelled"))
                return Results.BadRequest(new { error = "Invalid order status." });
            var updated = await service.UpdateStatusAsync(businessId, id, request.Status, ct);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        })
        .WithSummary("Update the status of an order.");

        group.MapPatch("/{id:guid}/payment", async (Guid businessId, Guid id, UpdatePaymentRequest request, [Microsoft.AspNetCore.Mvc.FromServices] IOrderService service, CancellationToken ct) =>
        {
            if (request.PaymentStatus is not ("unpaid" or "paid" or "partial" or "refunded"))
                return Results.BadRequest(new { error = "Invalid payment status." });
            if (request.PaymentMethod is not ("cash" or "card" or "transfer" or "mbway"))
                return Results.BadRequest(new { error = "Invalid payment method." });
            var updated = await service.UpdatePaymentAsync(
                businessId, id, request.PaymentMethod, request.PaymentStatus, ct);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        })
        .WithSummary("Update the payment information for an order.");
    }
}

public record CreateOrderRequest(Order Order, IEnumerable<OrderItem> Items);
public record UpdateOrderStatusRequest(string Status);
public record UpdatePaymentRequest(string PaymentMethod, string PaymentStatus);
