// Endpoints/ProductEndpoints.cs

using SBM.BprApi.Models;
using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class ProductEndpoints
{
    public static void MapProductEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/products")
                       .WithTags("Products")
                       .RequireAuthorization();

        group.MapGet("/", async (Guid businessId, bool? availableOnly, [Microsoft.AspNetCore.Mvc.FromServices] IProductService service, CancellationToken ct) =>
            Results.Ok(await service.GetByBakeryAsync(businessId, availableOnly ?? false, ct)))
        .WithSummary("List products for a bakery.")
        .AllowAnonymous();

        group.MapGet("/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] IProductService service, CancellationToken ct) =>
        {
            var product = await service.GetByIdAsync(businessId, id, ct);
            return product is null ? Results.NotFound() : Results.Ok(product);
        })
        .WithSummary("Get a single product by ID.")
        .AllowAnonymous();

        group.MapPost("/", async (Guid businessId, Product product, [Microsoft.AspNetCore.Mvc.FromServices] IProductService service, CancellationToken ct) =>
        {
            product.BakeryId = businessId;
            try
            {
                var created = await service.CreateAsync(product, ct);
                return Results.Created($"/api/bpr/{businessId}/products/{created.Id}", created);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .WithSummary("Create a new product.");

        group.MapPut("/{id:guid}", async (Guid businessId, Guid id, Product product, [Microsoft.AspNetCore.Mvc.FromServices] IProductService service, CancellationToken ct) =>
        {
            try
            {
                var updated = await service.UpdateAsync(businessId, id, product, ct);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .WithSummary("Update a product.");

        group.MapDelete("/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] IProductService service, CancellationToken ct) =>
        {
            var deleted = await service.DeleteAsync(businessId, id, ct);
            return deleted ? Results.NoContent() : Results.NotFound();
        })
        .WithSummary("Permanently delete a product.");

        // Category sub-resource
        group.MapGet("/categories", async (Guid businessId, [Microsoft.AspNetCore.Mvc.FromServices] IProductService service, CancellationToken ct) =>
            Results.Ok(await service.GetCategoriesAsync(businessId, ct)))
        .WithSummary("List product categories for a bakery.")
        .AllowAnonymous();

        group.MapPost("/categories", async (Guid businessId, ProductCategory category, [Microsoft.AspNetCore.Mvc.FromServices] IProductService service, CancellationToken ct) =>
        {
            category.BakeryId = businessId;
            try
            {
                var created = await service.CreateCategoryAsync(category, ct);
                return Results.Created($"/api/bpr/{businessId}/products/categories/{created.Id}", created);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .WithSummary("Create a new product category.");

        group.MapPut("/categories/{id:guid}", async (Guid businessId, Guid id, ProductCategory category, [Microsoft.AspNetCore.Mvc.FromServices] IProductService service, CancellationToken ct) =>
        {
            try
            {
                var updated = await service.UpdateCategoryAsync(businessId, id, category, ct);
                return updated is null ? Results.NotFound() : Results.Ok(updated);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .WithSummary("Update a product category.");

        group.MapDelete("/categories/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] IProductService service, CancellationToken ct) =>
            await service.DeleteCategoryAsync(businessId, id, ct) ? Results.NoContent() : Results.NotFound())
        .WithSummary("Remove a product category and unassign its products.");
    }
}
