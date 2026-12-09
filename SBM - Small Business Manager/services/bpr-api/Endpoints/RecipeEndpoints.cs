using SBM.BprApi.Models;
using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class RecipeEndpoints
{
    public static void MapRecipeEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/products/{productId:guid}/recipe")
            .WithTags("Product recipes").RequireAuthorization();
        group.MapGet("/", async (Guid businessId, Guid productId, IRecipeService service, CancellationToken ct) =>
        {
            var result = await service.GetAsync(businessId, productId, ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        });
        group.MapPut("/", async (Guid businessId, Guid productId, List<RecipeIngredientRequest> items, IRecipeService service, CancellationToken ct) =>
        {
            try
            {
                var result = await service.SaveAsync(businessId, productId, items, ct);
                return result is null ? Results.NotFound() : Results.Ok(result);
            }
            catch (ArgumentException ex) { return Results.BadRequest(new { error = ex.Message }); }
        });
    }
}
