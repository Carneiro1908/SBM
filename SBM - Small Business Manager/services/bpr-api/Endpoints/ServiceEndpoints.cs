// Endpoints/ServiceEndpoints.cs
// HTTP endpoints for managing bookable services (e.g., cake consultations, baking classes).

using SBM.BprApi.Models;
using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class ServiceEndpoints
{
    public static void MapServiceEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/services")
                       .WithTags("Services")
                       .RequireAuthorization();

        // GET /api/bpr/{businessId}/services
        group.MapGet("/", async (Guid businessId, [Microsoft.AspNetCore.Mvc.FromServices] IServiceService service, CancellationToken ct) =>
            Results.Ok(await service.GetByBakeryAsync(businessId, ct)))
        .WithSummary("List all bookable services for a bakery.")
        .AllowAnonymous();

        // GET /api/bpr/{businessId}/services/{id}
        group.MapGet("/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] IServiceService service, CancellationToken ct) =>
        {
            var svc = await service.GetByIdAsync(businessId, id, ct);
            return svc is null ? Results.NotFound() : Results.Ok(svc);
        })
        .WithSummary("Get a single service by ID.")
        .AllowAnonymous();

        // POST /api/bpr/{businessId}/services
        group.MapPost("/", async Task<IResult> (Guid businessId, Service svc, [Microsoft.AspNetCore.Mvc.FromServices] IServiceService service, CancellationToken ct) =>
        {
            svc.BakeryId = businessId;
            try
            {
                var created = await service.CreateAsync(svc, ct);
                return Results.Created($"/api/bpr/{businessId}/services/{created.Id}", created);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .WithSummary("Create a new bookable service.");

        // PUT /api/bpr/{businessId}/services/{id}
        group.MapPut("/{id:guid}", async Task<IResult> (Guid businessId, Guid id, Service svc, [Microsoft.AspNetCore.Mvc.FromServices] IServiceService service, CancellationToken ct) =>
        {
            try
            {
                var updated = await service.UpdateAsync(businessId, id, svc, ct);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .WithSummary("Update a service.");

        // DELETE /api/bpr/{businessId}/services/{id}
        group.MapDelete("/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] IServiceService service, CancellationToken ct) =>
        {
            var deleted = await service.DeactivateAsync(businessId, id, ct);
            return deleted ? Results.NoContent() : Results.NotFound();
        })
        .WithSummary("Deactivate a service.");
    }
}
