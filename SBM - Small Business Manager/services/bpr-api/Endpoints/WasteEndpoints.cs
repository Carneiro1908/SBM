// Endpoints/WasteEndpoints.cs

using SBM.BprApi.Models;
using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class WasteEndpoints
{
    public static void MapWasteEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/waste")
                       .WithTags("Smart Waste & Short Shelf-Life")
                       .RequireAuthorization();

        // GET /api/bpr/{businessId}/waste/report
        group.MapGet("/report", async (Guid businessId, DateOnly? from, DateOnly? to, [Microsoft.AspNetCore.Mvc.FromServices] IWasteService service, CancellationToken ct) =>
            Results.Ok(await service.GetWasteReportAsync(businessId, from, to, ct)))
        .WithSummary("Get shrinkage/waste report for a bakery.");

        // POST /api/bpr/{businessId}/waste
        group.MapPost("/", async Task<IResult> (Guid businessId, WasteRecord record, [Microsoft.AspNetCore.Mvc.FromServices] IWasteService service, CancellationToken ct) =>
        {
            record.BakeryId = businessId;
            try
            {
                var created = await service.RecordWasteAsync(record, ct);
                return Results.Created($"/api/bpr/{businessId}/waste/{created.Id}", created);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .WithSummary("Record a product/inventory waste entry.");

    }
}
