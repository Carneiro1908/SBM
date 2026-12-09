// Endpoints/BakeryEndpoints.cs

using SBM.BprApi.Models;
using SBM.BprApi.Services;
using SBM.BprApi.Data;
using Microsoft.EntityFrameworkCore;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace SBM.BprApi.Endpoints;

public static class BakeryEndpoints
{
    public static void MapBakeryEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr")
                       .WithTags("Bakeries")
                       .RequireAuthorization();

        group.MapGet("/", async (
            ClaimsPrincipal principal,
            [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service,
            CancellationToken ct) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId))
                return Results.Unauthorized();

            var isAdmin = principal.HasClaim("platform_admin", "true");
            var accessibleBusinessIds = principal.FindAll("business_access")
                .Select(claim => claim.Value.Split(':', 3))
                .Where(parts => parts.Length == 3 && parts[0] is "bakery" or "pastry" or "restaurant" or "pequeno-restaurante")
                .Select(parts => Guid.TryParse(parts[2], out var id) ? id : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .Distinct()
                .ToArray();
            return Results.Ok(await service.GetAllAsync(userId, isAdmin, accessibleBusinessIds, ct));
        })
        .WithSummary("List all active bakeries.");

        app.MapGet("/api/admin/bpr", async (
            ClaimsPrincipal principal,
            [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service,
            CancellationToken ct) =>
        {
            if (!principal.HasClaim("platform_admin", "true"))
                return Results.Forbid();
            return Results.Ok(await service.GetAllForAdminAsync(ct));
        })
        .WithTags("Platform administration")
        .RequireAuthorization("admin")
        .WithSummary("List all businesses, including inactive, for platform administrators.");

        var adminBakeries = app.MapGroup("/api/admin/bpr")
            .WithTags("Platform administration")
            .RequireAuthorization("admin");

        adminBakeries.MapGet("/{id:guid}/billing", async (Guid id, [Microsoft.AspNetCore.Mvc.FromServices] BakeryDbContext db, CancellationToken ct) =>
        {
            var bakery = await db.Bakeries.AsNoTracking().Include(item => item.BillingPayments)
                .FirstOrDefaultAsync(item => item.Id == id, ct);
            return bakery is null ? Results.NotFound() : Results.Ok(new BakeryBillingInfo(
                bakery.BillingPlan, bakery.BillingDueDate,
                bakery.BillingPayments.OrderByDescending(payment => payment.PaidAt)
                    .Select(payment => new BakeryBillingPaymentInfo(payment.Id, payment.PaidAt, payment.Amount, payment.Reference))));
        });

        adminBakeries.MapPut("/{id:guid}/billing", async (Guid id, BakeryBillingPlanRequest request, [Microsoft.AspNetCore.Mvc.FromServices] BakeryDbContext db, CancellationToken ct) =>
        {
            if (request.Plan is not ("monthly" or "semiannual" or "annual") || request.DueDate == default)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["billing"] = ["Escolha uma periodicidade válida e uma data de cobrança."] });
            var bakery = await db.Bakeries.FirstOrDefaultAsync(item => item.Id == id, ct);
            if (bakery is null) return Results.NotFound();
            bakery.BillingPlan = request.Plan;
            bakery.BillingDueDate = DateTime.SpecifyKind(request.DueDate.Date, DateTimeKind.Utc);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });

        adminBakeries.MapPost("/{id:guid}/billing/payments", async (Guid id, BakeryBillingPaymentRequest request, [Microsoft.AspNetCore.Mvc.FromServices] BakeryDbContext db, CancellationToken ct) =>
        {
            if (request.PaidAt == default || request.Amount <= 0 || request.Amount > 100000 || request.Reference?.Length > 255)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["payment"] = ["Indique uma data e um valor positivo válidos."] });
            var bakery = await db.Bakeries.FirstOrDefaultAsync(item => item.Id == id, ct);
            if (bakery is null) return Results.NotFound();
            var payment = new BakeryBillingPayment { BakeryId = id, PaidAt = DateTime.SpecifyKind(request.PaidAt.Date, DateTimeKind.Utc), Amount = request.Amount, Reference = string.IsNullOrWhiteSpace(request.Reference) ? null : request.Reference.Trim() };
            db.BakeryBillingPayments.Add(payment);
            if (bakery.BillingDueDate is { } dueDate)
            {
                var cycleAnchor = request.PaidAt.Date > dueDate.Date ? request.PaidAt.Date : dueDate.Date;
                bakery.BillingDueDate = cycleAnchor.AddMonths(bakery.BillingPlan switch { "semiannual" => 6, "annual" => 12, _ => 1 });
            }
            await db.SaveChangesAsync(ct);
            return Results.Created($"/api/admin/bpr/{id}/billing", new BakeryBillingPaymentInfo(payment.Id, payment.PaidAt, payment.Amount, payment.Reference));
        });

        adminBakeries.MapPost("/", async Task<IResult> (
            Bakery bakery,
            IConfiguration configuration,
            [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service,
            CancellationToken ct) =>
        {
            if (bakery.OwnerUserId == Guid.Empty || string.IsNullOrWhiteSpace(bakery.Name) || string.IsNullOrWhiteSpace(bakery.Slug))
                return Results.BadRequest(new { error = "Empresa, slug e responsável são obrigatórios." });
            var allowedTypes = configuration.GetSection("Tenant:AllowedBusinessTypeSlugs").Get<string[]>()
                ?? ["bakery", "pastry", "restaurant", "pequeno-restaurante"];
            if (!allowedTypes.Contains(bakery.BusinessTypeSlug, StringComparer.OrdinalIgnoreCase))
                return Results.BadRequest(new { error = "O tipo de negócio não está disponível neste servidor." });
            var created = await service.CreateAsync(bakery, ct);
            return Results.Created($"/api/bpr/{created.Id}", created);
        })
        .WithSummary("Create a business as a platform administrator.");

        adminBakeries.MapPut("/{id:guid}", async (
            Guid id,
            Bakery bakery,
            [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service,
            CancellationToken ct) =>
        {
            var updated = await service.UpdateAsync(id, bakery, true, ct);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        })
        .WithSummary("Edit all business details as a platform administrator.");

        adminBakeries.MapDelete("/{id:guid}", async Task<IResult> (
            Guid id,
            [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service,
            CancellationToken ct) =>
        {
            try
            {
                var deleted = await service.DeleteIfUnassignedAsync(id, ct);
                return deleted ? Results.NoContent() : Results.NotFound();
            }
            catch (InvalidOperationException exception)
            {
                return Results.Conflict(new { error = exception.Message, code = "business_has_members" });
            }
        })
        .WithSummary("Schedule permanent business deletion 14 days later only when it has no staff members.");

        adminBakeries.MapPut("/{id:guid}/owner", async (
            Guid id,
            SetBakeryOwnerRequest request,
            [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service,
            CancellationToken ct) =>
        {
            var updated = await service.SetOwnerAsync(id, request.OwnerUserId, ct);
            return updated ? Results.NoContent() : Results.NotFound();
        })
        .WithSummary("Transfer a business to another platform account.");

        adminBakeries.MapPut("/{id:guid}/status", async (
            Guid id,
            SetBakeryStatusRequest request,
            [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service,
            CancellationToken ct) =>
        {
            var updated = await service.SetActiveAsync(id, request.IsActive, ct);
            return updated ? Results.NoContent() : Results.NotFound();
        })
        .WithSummary("Activate or deactivate a business.");

        group.MapGet("/{id:guid}", async (Guid id, [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service, CancellationToken ct) =>
        {
            var bakery = await service.GetByIdAsync(id, ct);
            return bakery is null ? Results.NotFound() : Results.Ok(bakery);
        })
        .WithSummary("Get a bakery by ID.");

        group.MapPost("/", async Task<IResult> (
            Bakery bakery,
            ClaimsPrincipal principal,
            IConfiguration configuration,
            [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service,
            CancellationToken ct) =>
        {
            if (!Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId))
                return Results.Unauthorized();
            if (!principal.HasClaim("platform_admin", "true"))
            {
                bakery.OwnerUserId = userId;
                bakery.BillingDueDate = null;
                bakery.BillingPlan = "monthly";
                bakery.BusinessTypeSlug = configuration.GetSection("Tenant:AllowedBusinessTypeSlugs").Get<string[]>()?.FirstOrDefault() ?? "bakery";
            }

            var created = await service.CreateAsync(bakery, ct);
            return Results.Created($"/api/bpr/{created.Id}", created);
        })
        .WithSummary("Register a new bakery.");

        group.MapPut("/{id:guid}", async (
            Guid id,
            Bakery bakery,
            ClaimsPrincipal principal,
            [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service,
            CancellationToken ct) =>
        {
            var updated = await service.UpdateAsync(
                id, bakery, principal.HasClaim("platform_admin", "true"), ct);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        })
        .WithSummary("Update bakery details.");

        group.MapDelete("/{id:guid}", async (
            Guid id,
            ClaimsPrincipal principal,
            [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service,
            CancellationToken ct) =>
        {
            if (!principal.HasClaim("platform_admin", "true"))
            {
                var userId = Guid.TryParse(
                    principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out var parsedId)
                    ? parsedId
                    : Guid.Empty;
                if (userId == Guid.Empty)
                    return Results.Unauthorized();
            }

            try
            {
                var deleted = principal.HasClaim("platform_admin", "true")
                    ? await service.DeleteIfUnassignedAsync(id, ct)
                    : await service.DeleteAsync(id, ct);
                return deleted ? Results.NoContent() : Results.NotFound();
            }
            catch (InvalidOperationException exception)
            {
                return Results.Conflict(new { error = exception.Message, code = "business_has_members" });
            }
        })
        .WithSummary("Deactivate a bakery (soft delete).");

        // Settings sub-resource
        group.MapGet("/{businessId:guid}/settings", async (Guid businessId, [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service, CancellationToken ct) =>
        {
            var settings = await service.GetSettingsAsync(businessId, ct);
            return settings is null ? Results.NotFound() : Results.Ok(settings);
        })
        .WithSummary("Get bakery settings.");

        group.MapPut("/{businessId:guid}/settings", async Task<IResult> (Guid businessId, BakerySettings settings, [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service, CancellationToken ct) =>
        {
            try
            {
                var result = await service.UpsertSettingsAsync(businessId, settings, ct);
                return Results.Ok(result);
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .WithSummary("Update bakery settings.");

        group.MapGet("/{businessId:guid}/timezone", async (
            Guid businessId, [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service, CancellationToken ct) =>
        {
            var timezone = await service.GetTimezoneAsync(businessId, ct);
            return timezone is null ? Results.NotFound() : Results.Ok(new BakeryTimezoneResponse(timezone));
        })
        .WithSummary("Get the business timezone.");

        group.MapPut("/{businessId:guid}/timezone", async Task<IResult> (
            Guid businessId, SetBakeryTimezoneRequest request,
            [Microsoft.AspNetCore.Mvc.FromServices] IBakeryService service, CancellationToken ct) =>
        {
            try
            {
                var timezone = await service.SetTimezoneAsync(businessId, request.Timezone, ct);
                return timezone is null ? Results.NotFound() : Results.Ok(new BakeryTimezoneResponse(timezone));
            }
            catch (ArgumentException exception)
            {
                return Results.BadRequest(new { error = exception.Message });
            }
        })
        .WithSummary("Update the business timezone.");
    }
}

public sealed record BakeryBillingPlanRequest(string Plan, DateTime DueDate);
public sealed record BakeryBillingPaymentRequest(DateTime PaidAt, decimal Amount, string? Reference);
public sealed record BakeryBillingPaymentInfo(Guid Id, DateTime PaidAt, decimal Amount, string? Reference);
public sealed record BakeryBillingInfo(string Plan, DateTime? DueDate, IEnumerable<BakeryBillingPaymentInfo> Payments);

public sealed record SetBakeryOwnerRequest(Guid OwnerUserId);
public sealed record SetBakeryStatusRequest(bool IsActive);
public sealed record SetBakeryTimezoneRequest(string Timezone);
public sealed record BakeryTimezoneResponse(string Timezone);
