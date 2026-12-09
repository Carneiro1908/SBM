// Endpoints/PredictiveEndpoints.cs

using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class PredictiveEndpoints
{
    public static void MapPredictiveEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/predictive")
                       .WithTags("Predictive Production Analytics")
                       .RequireAuthorization();

        // GET /api/bpr/{businessId}/predictive/recommendations?date=YYYY-MM-DD&weather=sunny
        group.MapGet("/recommendations", async (
            Guid businessId, DateOnly? date, string? weather, [Microsoft.AspNetCore.Mvc.FromServices] IPredictiveService service, CancellationToken ct) =>
        {
            var targetDate = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
            var recommendations = await service.GetBatchRecommendationsAsync(businessId, targetDate, weather ?? "sunny", ct);
            return Results.Ok(recommendations);
        })
        .WithSummary("Get AI-driven batch size recommendations combining day of week and weather forecast.");
    }
}
