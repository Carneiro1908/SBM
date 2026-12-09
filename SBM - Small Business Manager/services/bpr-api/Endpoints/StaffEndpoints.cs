using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Endpoints;

public static class StaffEndpoints
{
    public static void MapStaffEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/staff").RequireAuthorization().WithTags("Staff");
        var protector = app.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("SBM.BprApi.NtfyTopics.v1");
        group.MapGet("/", async (Guid businessId, [Microsoft.AspNetCore.Mvc.FromServices] BakeryDbContext db, CancellationToken ct) =>
            Results.Ok(await db.StaffMembers.AsNoTracking().Where(s => s.BakeryId == businessId)
                .OrderBy(s => s.DisplayName).Select(s => new StaffResponse(s.Id, s.DisplayName, s.Role, s.Bio, s.Email, s.Phone, s.Salary, s.IsActive, s.HiredAt, s.TerminatedAt, s.NtfyTopicProtected != null)).ToListAsync(ct)));
        group.MapPost("/", async (Guid businessId, StaffRequest request, [Microsoft.AspNetCore.Mvc.FromServices] BakeryDbContext db, CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.DisplayName)) return Results.BadRequest(new { error = "Indique o nome do funcionário." });
            var staff = new StaffMember { BakeryId = businessId, DisplayName = request.DisplayName.Trim(), Role = request.Role?.Trim() ?? "baker", Bio = request.Bio, Email = request.Email, Phone = request.Phone, Salary = request.Salary, HiredAt = request.HiredAt, TerminatedAt = request.TerminatedAt, IsActive = request.IsActive };
            staff.UserId = staff.Id;
            db.StaffMembers.Add(staff); await db.SaveChangesAsync(ct);
            return Results.Created($"/api/bpr/{businessId}/staff/{staff.Id}", new StaffResponse(staff.Id, staff.DisplayName, staff.Role, staff.Bio, staff.Email, staff.Phone, staff.Salary, staff.IsActive, staff.HiredAt, staff.TerminatedAt, false));
        });
        group.MapPut("/{id:guid}", async (Guid businessId, Guid id, StaffRequest request, [Microsoft.AspNetCore.Mvc.FromServices] BakeryDbContext db, CancellationToken ct) =>
        {
            var staff = await db.StaffMembers.FirstOrDefaultAsync(s => s.Id == id && s.BakeryId == businessId, ct);
            if (staff is null) return Results.NotFound();
            if (string.IsNullOrWhiteSpace(request.DisplayName)) return Results.BadRequest(new { error = "Indique o nome do funcionário." });
            staff.DisplayName = request.DisplayName.Trim(); staff.Role = request.Role?.Trim() ?? "baker"; staff.Bio = request.Bio; staff.Email = request.Email; staff.Phone = request.Phone; staff.Salary = request.Salary; staff.HiredAt = request.HiredAt; staff.TerminatedAt = request.TerminatedAt; staff.IsActive = request.IsActive;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new StaffResponse(staff.Id, staff.DisplayName, staff.Role, staff.Bio, staff.Email, staff.Phone, staff.Salary, staff.IsActive, staff.HiredAt, staff.TerminatedAt, staff.NtfyTopicProtected != null));
        });
        group.MapPut("/{id:guid}/ntfy-topic", async (Guid businessId, Guid id, StaffNtfyTopicRequest request, [Microsoft.AspNetCore.Mvc.FromServices] BakeryDbContext db, CancellationToken ct) =>
        {
            var staff = await db.StaffMembers.FirstOrDefaultAsync(s => s.Id == id && s.BakeryId == businessId, ct);
            if (staff is null) return Results.NotFound();
            var topic = request.Topic?.Trim();
            if (topic is not { Length: >= 1 and <= 64 } || !System.Text.RegularExpressions.Regex.IsMatch(topic, "^[A-Za-z0-9_-]+$")) return Results.BadRequest(new { error = "Indique um tópico ntfy válido (1 a 64 caracteres: letras, números, _ ou -)." });
            staff.NtfyTopicProtected = protector.Protect(topic); await db.SaveChangesAsync(ct);
            return Results.NoContent();
        });
        group.MapDelete("/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] BakeryDbContext db, CancellationToken ct) =>
        {
            var staff = await db.StaffMembers.FirstOrDefaultAsync(s => s.Id == id && s.BakeryId == businessId, ct);
            if (staff is null) return Results.NotFound();
            db.StaffMembers.Remove(staff); await db.SaveChangesAsync(ct); return Results.NoContent();
        });
    }
}

public sealed record StaffRequest(string DisplayName, string? Role, string? Bio, string? Email, string? Phone, decimal? Salary, DateOnly? HiredAt, DateOnly? TerminatedAt, bool IsActive = true);
public sealed record StaffNtfyTopicRequest(string? Topic);
public sealed record StaffResponse(Guid Id, string DisplayName, string Role, string? Bio, string? Email, string? Phone, decimal? Salary, bool IsActive, DateOnly? HiredAt, DateOnly? TerminatedAt, bool HasNtfyTopic);
