// Endpoints/CustomerEndpoints.cs

using SBM.BprApi.Models;
using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class CustomerEndpoints
{
    public static void MapCustomerEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/customers")
                       .WithTags("Customers")
                       .RequireAuthorization();

        group.MapGet("/", async (Guid businessId, string? search, [Microsoft.AspNetCore.Mvc.FromServices] ICustomerService service, CancellationToken ct) =>
            Results.Ok((await service.GetByBakeryAsync(businessId, search, ct)).Select(CustomerResponse.From)))
        .WithSummary("List customers for a bakery with optional search.");

        group.MapGet("/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] ICustomerService service, CancellationToken ct) =>
        {
            var customer = await service.GetByIdAsync(businessId, id, ct);
            return customer is null ? Results.NotFound() : Results.Ok(CustomerResponse.From(customer));
        })
        .WithSummary("Get a customer by ID.");

        group.MapPost("/", async (Guid businessId, CreateCustomerRequest request, [Microsoft.AspNetCore.Mvc.FromServices] ICustomerService service, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.FullName))
                return Results.BadRequest(new { error = "O nome do cliente é obrigatório." });

            var customer = new Customer
            {
                Id = request.Id ?? Guid.NewGuid(),
                BakeryId = businessId,
                FullName = request.FullName.Trim(),
                Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim(),
                Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim()
            };
            try
            {
                var created = await service.CreateAsync(customer, ct);
                return Results.Created($"/api/bpr/{businessId}/customers/{created.Id}", CustomerResponse.From(created));
            }
            catch (InvalidOperationException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
        })
        .WithSummary("Register a new customer.");

        group.MapPut("/{id:guid}", async Task<IResult> (Guid businessId, Guid id, Customer customer, [Microsoft.AspNetCore.Mvc.FromServices] ICustomerService service, CancellationToken ct) =>
        {
            try
            {
                var updated = await service.UpdateAsync(businessId, id, customer, ct);
                return updated is null ? Results.NotFound() : Results.Ok(CustomerResponse.From(updated));
            }
            catch (InvalidOperationException exception)
            {
                return Results.Conflict(new { error = exception.Message });
            }
        })
        .WithSummary("Update customer details.");

        group.MapDelete("/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] ICustomerService service, CancellationToken ct) =>
        {
            var deactivated = await service.DeactivateAsync(businessId, id, ct);
            return deactivated ? Results.NoContent() : Results.NotFound();
        })
        .WithSummary("Deactivate a customer.");
    }
}

public sealed record CreateCustomerRequest(string FullName, string? Email = null, string? Phone = null, string? Notes = null, Guid? Id = null);
public sealed record CustomerResponse(Guid Id, Guid BakeryId, Guid? UserId, string FullName, string? Email,
    string? Phone, string? Notes, bool IsActive, DateTime CreatedAt, DateTime UpdatedAt, LoyaltyResponse? LoyaltyAccount)
{
    public static CustomerResponse From(Customer customer) => new(
        customer.Id, customer.BakeryId, customer.UserId, customer.FullName, customer.Email, customer.Phone,
        customer.Notes, customer.IsActive, customer.CreatedAt, customer.UpdatedAt,
        customer.LoyaltyAccount is null ? null : new LoyaltyResponse(customer.LoyaltyAccount.PointsBalance,
            customer.LoyaltyAccount.TotalEarned, customer.LoyaltyAccount.TotalRedeemed));
}
public sealed record LoyaltyResponse(int PointsBalance, int TotalEarned, int TotalRedeemed);
