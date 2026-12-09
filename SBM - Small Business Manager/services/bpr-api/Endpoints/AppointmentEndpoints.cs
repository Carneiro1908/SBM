// Endpoints/AppointmentEndpoints.cs
// HTTP endpoints for scheduling and managing appointments.

using SBM.BprApi.Models;
using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class AppointmentEndpoints
{
    public static void MapAppointmentEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/appointments")
                       .WithTags("Appointments")
                       .RequireAuthorization();

        // GET /api/bpr/{businessId}/appointments
        group.MapGet("/", async (
            Guid businessId,
            DateOnly? from,
            DateOnly? to,
            [Microsoft.AspNetCore.Mvc.FromServices] IAppointmentService service,
            CancellationToken ct) =>
        {
            var appointments = await service.GetByBakeryAsync(businessId, from, to, ct);
            return Results.Ok(appointments);
        })
        .WithSummary("List appointments for a bakery, optionally filtered by date range.");

        // GET /api/bpr/{businessId}/appointments/{id}
        group.MapGet("/{id:guid}", async (
            Guid businessId,
            Guid id,
            [Microsoft.AspNetCore.Mvc.FromServices] IAppointmentService service,
            CancellationToken ct) =>
        {
            var appointment = await service.GetByIdAsync(businessId, id, ct);
            return appointment is null ? Results.NotFound() : Results.Ok(appointment);
        })
        .WithSummary("Get a single appointment by ID.");

        // GET /api/bpr/{businessId}/appointments/slots?serviceId=&date=
        // Returns available time slots for booking
        group.MapGet("/slots", async (
            Guid businessId,
            Guid serviceId,
            DateOnly date,
            [Microsoft.AspNetCore.Mvc.FromServices] IAppointmentService service,
            CancellationToken ct) =>
        {
            var slots = await service.GetAvailableSlotsAsync(businessId, serviceId, date, ct);
            return Results.Ok(slots.Select(s => s.ToString("HH:mm")));
        })
        .WithSummary("Get available appointment slots for a service on a given date.")
        .AllowAnonymous();  // public: customers can check availability without logging in

        // POST /api/bpr/{businessId}/appointments
        group.MapPost("/", async Task<IResult> (
            Guid businessId,
            Appointment appointment,
            [Microsoft.AspNetCore.Mvc.FromServices] IAppointmentService service,
            CancellationToken ct) =>
        {
            try
            {
                appointment.BakeryId = businessId;
                var created = await service.CreateAsync(appointment, ct);
                return Results.Created($"/api/bpr/{businessId}/appointments/{created.Id}", created);
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return Results.Conflict(new { error = ex.Message });
            }
            catch (TimeZoneNotFoundException ex)
            {
                return Results.BadRequest(new { error = $"Fuso horário do negócio inválido: {ex.Message}" });
            }
            catch (InvalidTimeZoneException ex)
            {
                return Results.BadRequest(new { error = $"Fuso horário do negócio inválido: {ex.Message}" });
            }
        })
        .WithSummary("Create a new appointment.");

        // PATCH /api/bpr/{businessId}/appointments/{id}/status
        group.MapPatch("/{id:guid}/status", async (
            Guid businessId,
            Guid id,
            UpdateStatusRequest request,
            [Microsoft.AspNetCore.Mvc.FromServices] IAppointmentService service,
            CancellationToken ct) =>
        {
            if (request.Status is not ("pending" or "confirmed" or "in_progress" or "completed" or "cancelled" or "no_show"))
                return Results.BadRequest(new { error = "Invalid appointment status." });
            var updated = await service.UpdateStatusAsync(businessId, id, request.Status, request.Reason, ct);
            return updated is null ? Results.NotFound() : Results.Ok(updated);
        })
        .WithSummary("Update the status of an appointment.");

        // DELETE /api/bpr/{businessId}/appointments/{id}
        group.MapDelete("/{id:guid}", async (
            Guid businessId,
            Guid id,
            [Microsoft.AspNetCore.Mvc.FromServices] IAppointmentService service,
            CancellationToken ct) =>
        {
            var deleted = await service.DeleteAsync(businessId, id, ct);
            return deleted ? Results.NoContent() : Results.NotFound();
        })
        .WithSummary("Delete an appointment.");
    }
}

public record UpdateStatusRequest(string Status, string? Reason);
