using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class CustomOrderEndpoints
{
    public static void MapCustomOrderEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/custom-orders").WithTags("Custom orders").RequireAuthorization();
        group.MapGet("/", async (Guid businessId, ICustomOrderService service, CancellationToken ct) => Results.Ok(await service.GetAsync(businessId, ct)));
        group.MapPost("/", async Task<IResult> (Guid businessId, CreateCustomOrderInput input, ICustomOrderService service, CancellationToken ct) => {
            try {
                var created = await service.CreateAsync(businessId, input, ct);
                return Results.Created($"/api/bpr/{businessId}/custom-orders/{created.Id}", created);
            } catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
        });
        group.MapPatch("/{id:guid}/status", async Task<IResult> (Guid businessId, Guid id, CustomOrderStatusInput input, ICustomOrderService service, CancellationToken ct) => {
            try {
                var updated = await service.SetStatusAsync(businessId, id, input.Status, ct);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            } catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
        });
    }
}

public sealed record CustomOrderStatusInput(string Status);
