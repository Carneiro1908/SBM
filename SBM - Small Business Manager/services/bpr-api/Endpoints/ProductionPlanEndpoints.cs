// Endpoints/ProductionPlanEndpoints.cs

using SBM.BprApi.Models;
using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class ProductionPlanEndpoints
{
    public static void MapProductionPlanEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/production-plans")
                       .WithTags("Production Plans")
                       .RequireAuthorization();

        group.MapGet("/", async (Guid businessId, DateOnly? date, [Microsoft.AspNetCore.Mvc.FromServices] IProductionPlanService service, CancellationToken ct) =>
            Results.Ok(await service.GetByBakeryAsync(businessId, date, ct)))
        .WithSummary("List production plans, optionally filtered by date.");

        group.MapGet("/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] IProductionPlanService service, CancellationToken ct) =>
        {
            var plan = await service.GetByIdAsync(businessId, id, ct);
            return plan is null ? Results.NotFound() : Results.Ok(plan);
        })
        .WithSummary("Get a single production plan by ID.");

        group.MapPost("/", async Task<IResult> (Guid businessId, ProductionPlan plan, [Microsoft.AspNetCore.Mvc.FromServices] IProductionPlanService service, CancellationToken ct) =>
        {
            if (HasInvalidNotificationSchedule(plan))
                return Results.BadRequest(new { error = "Informe juntos o horário de produção e uma duração de fermentação maior que zero." });

            plan.BakeryId = businessId;
            try
            {
                var created = await service.CreateAsync(plan, ct);
                return Results.Created($"/api/bpr/{businessId}/production-plans/{created.Id}", created);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (InvalidOperationException exception)
            {
                return Results.Conflict(new { error = exception.Message });
            }
        })
        .WithSummary("Create a new production plan entry.");

        group.MapPut("/{id:guid}", async Task<IResult> (Guid businessId, Guid id, ProductionPlan plan, [Microsoft.AspNetCore.Mvc.FromServices] IProductionPlanService service, CancellationToken ct) =>
        {
            if (HasInvalidNotificationSchedule(plan))
                return Results.BadRequest(new { error = "Informe juntos o horário de produção e uma duração de fermentação maior que zero." });

            try
            {
                var updated = await service.UpdateAsync(businessId, id, plan, ct);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
            catch (InvalidOperationException exception)
            {
                return Results.Conflict(new { error = exception.Message });
            }
        })
        .WithSummary("Update a production plan entry.");

        group.MapDelete("/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] IProductionPlanService service, CancellationToken ct) =>
        {
            var deleted = await service.DeleteAsync(businessId, id, ct);
            return deleted ? Results.NoContent() : Results.NotFound();
        })
        .WithSummary("Delete a production plan entry.");
    }

    private static bool HasInvalidNotificationSchedule(ProductionPlan plan) =>
        plan.PlannedStartTime.HasValue != plan.FermentationDurationMinutes.HasValue ||
        plan.FermentationDurationMinutes is <= 0;
}
