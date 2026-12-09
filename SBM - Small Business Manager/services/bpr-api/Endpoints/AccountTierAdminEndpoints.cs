using SBM.BprApi.Models;
using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class AccountTierAdminEndpoints
{
    private static readonly System.Text.RegularExpressions.Regex TierCodePattern =
        new("^[a-z0-9]+(?:-[a-z0-9]+)*$", System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    public static void MapAccountTierAdminEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin/account-tiers")
            .WithTags("Platform administration - Account tiers")
            .RequireAuthorization("admin");

        group.MapGet("/definitions", async (
            [Microsoft.AspNetCore.Mvc.FromServices] IAccountTierService service,
            CancellationToken ct) => Results.Ok(await service.GetDefinitionsAsync(ct)));

        group.MapPost("/definitions", async (
            SaveAccountTierDefinitionRequest request,
            [Microsoft.AspNetCore.Mvc.FromServices] IAccountTierService service,
            CancellationToken ct) =>
        {
            var errors = Validate(request);
            if (errors is not null)
                return Results.ValidationProblem(errors);
            return await service.SaveDefinitionAsync(request, create: true, ct)
                ? Results.Created($"/api/admin/account-tiers/definitions/{request.Code}", request)
                : Results.Conflict(new { error = "A tier with this code already exists." });
        });

        group.MapPut("/definitions/{code}", async (
            string code,
            SaveAccountTierDefinitionRequest request,
            [Microsoft.AspNetCore.Mvc.FromServices] IAccountTierService service,
            CancellationToken ct) =>
        {
            if (!string.Equals(code, request.Code, StringComparison.Ordinal))
                return Results.BadRequest(new { error = "The tier code in the route and body must match." });
            var errors = Validate(request);
            if (errors is not null)
                return Results.ValidationProblem(errors);
            return await service.SaveDefinitionAsync(request, create: false, ct)
                ? Results.NoContent()
                : Results.NotFound();
        });

        group.MapDelete("/definitions/{code}", async (
            string code,
            [Microsoft.AspNetCore.Mvc.FromServices] IAccountTierService service,
            CancellationToken ct) =>
            await service.DeleteDefinitionAsync(code, ct)
                ? Results.NoContent()
                : Results.Conflict(new { error = "The tier is assigned to an account or does not exist." }));

        group.MapGet("/", async (
            [Microsoft.AspNetCore.Mvc.FromServices] IAccountTierService service,
            CancellationToken ct) =>
            Results.Ok(await service.GetAllUsageAsync(ct)));

        group.MapPost("/usage", async (
            GetAccountTierUsageRequest? request,
            [Microsoft.AspNetCore.Mvc.FromServices] IAccountTierService service,
            CancellationToken ct) =>
        {
            if (request?.OwnerUserIds is null || request.OwnerUserIds.Count > 1000 ||
                request.OwnerUserIds.Any(id => id == Guid.Empty))
                return Results.BadRequest(new { error = "Provide up to 1000 valid owner account IDs." });

            return Results.Ok(await service.GetUsageBatchAsync(request.OwnerUserIds, ct));
        });

        group.MapPut("/{ownerUserId:guid}", async (
            Guid ownerUserId,
            SetAccountTierRequest request,
            [Microsoft.AspNetCore.Mvc.FromServices] IAccountTierService service,
            CancellationToken ct) =>
        {
            if (!await service.IsTierSupportedAsync(request.Tier, ct))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["tier"] = ["Choose a tier from the configured catalog."]
                });

            await service.SetTierAsync(ownerUserId, request.Tier, ct);
            return Results.Ok(await service.GetUsageAsync(ownerUserId, ct));
        })
        .WithSummary("Assign a resource tier to a platform account.");
    }

    public sealed record GetAccountTierUsageRequest(IReadOnlyList<Guid> OwnerUserIds);

    private static Dictionary<string, string[]>? Validate(SaveAccountTierDefinitionRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.Code) || request.Code.Length > 50 || !TierCodePattern.IsMatch(request.Code))
            errors["code"] = ["Use a lowercase code with letters, numbers, and hyphens."];
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 100)
            errors["name"] = ["A name of at most 100 characters is required."];
        if (request.Classification is not ("commercial" or "custom"))
            errors["classification"] = ["Choose commercial or custom."];
        if (request.BusinessLimit < 1 || request.BusinessLimit > 100000)
            errors["businessLimit"] = ["Business limit must be between 1 and 100000."];
        if (request.UserLimit < 1 || request.UserLimit > 100000)
            errors["userLimit"] = ["User limit must be between 1 and 100000."];
        return errors.Count == 0 ? null : errors;
    }
}
