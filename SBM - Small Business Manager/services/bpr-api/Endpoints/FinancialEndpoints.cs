// Endpoints/FinancialEndpoints.cs

using SBM.BprApi.Models;
using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class FinancialEndpoints
{
    public static void MapFinancialEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/financial")
                       .WithTags("Financial")
                       .RequireAuthorization();

        group.MapGet("/transactions", async (Guid businessId, DateOnly? from, DateOnly? to, [Microsoft.AspNetCore.Mvc.FromServices] IFinancialService service, CancellationToken ct) =>
            Results.Ok(await service.GetByBakeryAsync(businessId, from, to, ct)))
        .WithSummary("List financial transactions in a date range.");

        group.MapPost("/transactions", async (Guid businessId, FinancialTransaction transaction, [Microsoft.AspNetCore.Mvc.FromServices] IFinancialService service, CancellationToken ct) =>
        {
            transaction.BakeryId = businessId;
            try
            {
                var created = await service.CreateAsync(transaction, ct);
                return Results.Created($"/api/bpr/{businessId}/financial/transactions/{created.Id}", created);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .WithSummary("Record a new financial transaction.");

        group.MapPut("/transactions/{transactionId:guid}", async (Guid businessId, Guid transactionId, FinancialTransaction changes, [Microsoft.AspNetCore.Mvc.FromServices] IFinancialService service, CancellationToken ct) =>
        {
            try
            {
                var updated = await service.UpdateAsync(businessId, transactionId, changes, ct);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
        }).WithSummary("Update a manually recorded financial transaction.");

        group.MapDelete("/transactions/{transactionId:guid}", async (Guid businessId, Guid transactionId, [Microsoft.AspNetCore.Mvc.FromServices] IFinancialService service, CancellationToken ct) =>
        {
            try { return await service.DeleteAsync(businessId, transactionId, ct) ? Results.NoContent() : Results.NotFound(); }
            catch (ArgumentException exception) { return Results.BadRequest(new { error = exception.Message }); }
        }).WithSummary("Undo a manually recorded financial transaction.");

        group.MapPost("/import-pos", async Task<IResult> (
            Guid businessId, PosSaleImportRequest request, [Microsoft.AspNetCore.Mvc.FromServices] IFinancialService service, CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await service.ImportPosSalesAsync(businessId, request, ct));
            }
            catch (PosImportAlreadyExistsException)
            {
                return Results.Conflict(new { error = "Este ficheiro de caixa já foi importado." });
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        })
        .WithSummary("Import itemized point-of-sale sales into the financial ledger.");

        group.MapGet("/summary", async (Guid businessId, DateOnly from, DateOnly to, [Microsoft.AspNetCore.Mvc.FromServices] IFinancialService service, CancellationToken ct) =>
        {
            var summary = await service.GetSummaryAsync(businessId, from, to, ct);
            return Results.Ok(summary);
        })
        .WithSummary("Get a financial summary (income, expenses, profit) for a period.");
    }
}
