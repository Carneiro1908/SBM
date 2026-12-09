// Services/AppointmentService.cs
// Handles all business logic related to appointments.

using Microsoft.EntityFrameworkCore;
using System.Data;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public interface IAppointmentService
{
    Task<IEnumerable<Appointment>> GetByBakeryAsync(Guid bakeryId, DateOnly? from, DateOnly? to, CancellationToken ct = default);
    Task<Appointment?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Appointment?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
    Task<Appointment> CreateAsync(Appointment appointment, CancellationToken ct = default);
    Task<Appointment?> UpdateStatusAsync(Guid id, string status, string? reason, CancellationToken ct = default);
    Task<Appointment?> UpdateStatusAsync(Guid bakeryId, Guid id, string status, string? reason, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
    Task<IEnumerable<TimeOnly>> GetAvailableSlotsAsync(Guid bakeryId, Guid serviceId, DateOnly date, CancellationToken ct = default);
}

public class AppointmentService(BakeryDbContext db, INtfyNotificationService notificationService) : IAppointmentService
{
    public async Task<IEnumerable<Appointment>> GetByBakeryAsync(
        Guid bakeryId, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var query = db.Appointments
            .Include(a => a.Service)
            .Include(a => a.Customer)
            .Include(a => a.StaffMember)
            .Where(a => a.BakeryId == bakeryId);

        if (from.HasValue)
        {
            var fromUtc = from.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(a => a.ScheduledAt >= fromUtc);
        }

        if (to.HasValue)
        {
            var toUtc = to.Value.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
            query = query.Where(a => a.ScheduledAt <= toUtc);
        }

        return await query
            .OrderBy(a => a.ScheduledAt)
            .ToListAsync(ct);
    }

    public async Task<Appointment?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        return await db.Appointments
            .Include(a => a.Service)
            .Include(a => a.Customer)
            .Include(a => a.StaffMember)
            .FirstOrDefaultAsync(a => a.Id == id, ct);
    }

    public async Task<Appointment?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
        => await db.Appointments
            .Include(a => a.Service)
            .Include(a => a.Customer)
            .Include(a => a.StaffMember)
            .FirstOrDefaultAsync(a => a.Id == id && a.BakeryId == bakeryId, ct);

    public async Task<Appointment> CreateAsync(Appointment appointment, CancellationToken ct = default)
    {
        if (appointment.Status is not ("pending" or "confirmed"))
            throw new ArgumentException("A new appointment must be pending or confirmed.");

        // Serialize competing bookings for the same bakery and recheck capacity
        // inside the transaction before writing the appointment and reminder.
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var service = await db.Services.FirstOrDefaultAsync(item =>
                item.Id == appointment.ServiceId && item.BakeryId == appointment.BakeryId && item.IsActive, ct)
            ?? throw new ArgumentException("Service not found.");
        if (service.DurationMinutes is < 1 or > 1440)
            throw new SBM.BprApi.Middleware.DomainConflictException("A duração configurada para este serviço é inválida.");
        if (!await db.Customers.AnyAsync(customer =>
                customer.Id == appointment.CustomerId && customer.BakeryId == appointment.BakeryId && customer.IsActive, ct))
            throw new ArgumentException("Customer not found in this business.");
        if (appointment.StaffMemberId.HasValue && !await db.StaffMembers.AnyAsync(staff =>
                staff.Id == appointment.StaffMemberId && staff.BakeryId == appointment.BakeryId && staff.IsActive, ct))
            throw new ArgumentException("Staff member not found in this business.");

        var settings = await db.BakerySettings.AsNoTracking()
            .FirstOrDefaultAsync(value => value.BakeryId == appointment.BakeryId, ct);
        var minimumNoticeHours = settings?.MinNoticeHours ?? 1;
        var bookingWindowDays = settings?.BookingWindowDays ?? 30;
        var capacity = settings?.MaxConcurrentAppointments ?? 1;
        if (bookingWindowDays is < 1 or > 365 || capacity is < 1 or > 100 ||
            minimumNoticeHours is < 0 or > 8760)
            throw new SBM.BprApi.Middleware.DomainConflictException("As definições de marcação deste negócio são inválidas.");
        var minimumNotice = TimeSpan.FromHours(minimumNoticeHours);

        var now = DateTime.UtcNow;
        appointment.ScheduledAt = appointment.ScheduledAt.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(appointment.ScheduledAt, DateTimeKind.Utc)
            : appointment.ScheduledAt.ToUniversalTime();
        if (appointment.ScheduledAt < now.Add(minimumNotice) ||
            appointment.ScheduledAt > now.AddDays(bookingWindowDays))
            throw new ArgumentException("A marcação está fora do prazo permitido para reservas.");

        appointment.EndsAt = appointment.ScheduledAt.AddMinutes(service.DurationMinutes);
        var overlappingAppointments = await db.Appointments.CountAsync(existing =>
            existing.BakeryId == appointment.BakeryId &&
            existing.Status != "cancelled" && existing.Status != "no_show" &&
            existing.ScheduledAt < appointment.EndsAt && existing.EndsAt > appointment.ScheduledAt, ct);
        if (overlappingAppointments >= capacity)
            throw new SBM.BprApi.Middleware.DomainConflictException("Não existe capacidade disponível nesse horário.");

        appointment.Bakery = null!;
        appointment.Service = null!;
        appointment.Customer = null!;
        appointment.StaffMember = null;
        db.Appointments.Add(appointment);
        if (appointment.SendReminderNotification)
            await notificationService.ScheduleAppointmentNotificationAsync(appointment, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return (await GetByIdAsync(appointment.BakeryId, appointment.Id, ct))!;
    }

    public async Task<Appointment?> UpdateStatusAsync(
        Guid id, string status, string? reason, CancellationToken ct = default)
        => await UpdateStatusAsyncCore(null, id, status, reason, ct);

    public async Task<Appointment?> UpdateStatusAsync(
        Guid bakeryId, Guid id, string status, string? reason, CancellationToken ct = default)
        => await UpdateStatusAsyncCore(bakeryId, id, status, reason, ct);

    private async Task<Appointment?> UpdateStatusAsyncCore(
        Guid? bakeryId, Guid id, string status, string? reason, CancellationToken ct)
    {
        var appointment = await db.Appointments.FirstOrDefaultAsync(
            item => item.Id == id && (!bakeryId.HasValue || item.BakeryId == bakeryId), ct);
        if (appointment is null) return null;

        appointment.Status = status;
        appointment.UpdatedAt = DateTime.UtcNow;

        if (!string.IsNullOrWhiteSpace(reason))
            appointment.CancellationReason = reason;

        if (status == "cancelled")
        {
            var scheduledReminder = await db.NotificationLogs.FirstOrDefaultAsync(
                notification => notification.BakeryId == appointment.BakeryId &&
                    notification.AlertKey == $"appointment-reminder:{appointment.Id}" &&
                    notification.Status == "scheduled",
                ct);
            if (scheduledReminder is not null)
                scheduledReminder.Status = "cancelled";
        }

        await db.SaveChangesAsync(ct);
        return bakeryId.HasValue
            ? await GetByIdAsync(bakeryId.Value, id, ct)
            : await GetByIdAsync(id, ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
        => await DeleteAsyncCore(null, id, ct);

    public async Task<bool> DeleteAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
        => await DeleteAsyncCore(bakeryId, id, ct);

    private async Task<bool> DeleteAsyncCore(Guid? bakeryId, Guid id, CancellationToken ct)
    {
        var appointment = await db.Appointments.FirstOrDefaultAsync(
            item => item.Id == id && (!bakeryId.HasValue || item.BakeryId == bakeryId), ct);
        if (appointment is null) return false;

        var scheduledReminder = await db.NotificationLogs.FirstOrDefaultAsync(
            notification => notification.BakeryId == appointment.BakeryId &&
                notification.AlertKey == $"appointment-reminder:{appointment.Id}" &&
                notification.Status == "scheduled",
            ct);
        if (scheduledReminder is not null)
            scheduledReminder.Status = "cancelled";

        db.Appointments.Remove(appointment);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<IEnumerable<TimeOnly>> GetAvailableSlotsAsync(
        Guid bakeryId, Guid serviceId, DateOnly date, CancellationToken ct = default)
    {
        // Load bakery settings and service details
        var settings = await db.BakerySettings.FindAsync([bakeryId], ct);
        var service  = await db.Services.FirstOrDefaultAsync(
            item => item.Id == serviceId && item.BakeryId == bakeryId && item.IsActive, ct);

        if (settings is null || service is null)
            return [];
        if (service.DurationMinutes is < 1 or > 1440 ||
            settings.AppointmentSlotMinutes is < 5 or > 240 ||
            settings.MaxConcurrentAppointments is < 1 or > 100 ||
            settings.BookingWindowDays is < 1 or > 365 ||
            settings.MinNoticeHours is < 0 or > 8760)
            throw new SBM.BprApi.Middleware.DomainConflictException("As definições de marcação deste negócio são inválidas.");

        var now = DateTime.UtcNow;
        var earliestBooking = now.AddHours(settings.MinNoticeHours);
        var latestBooking = now.AddDays(settings.BookingWindowDays);
        var requestedDayStart = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var requestedDayEnd = date.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
        if (requestedDayEnd < earliestBooking || requestedDayStart > latestBooking)
            return [];

        // Calculate all existing appointments that day to find conflicts
        var dayStart = requestedDayStart;
        var dayEnd   = requestedDayEnd;

        var booked = await db.Appointments
            .Where(a =>
                a.BakeryId == bakeryId &&
                a.ScheduledAt < dayEnd &&
                a.EndsAt > dayStart &&
                a.Status != "cancelled" &&
                a.Status != "no_show")
            .Select(a => new { a.ScheduledAt, a.EndsAt })
            .ToListAsync(ct);

        // Generate candidate slots from 07:00 to 19:00 using the slot interval
        var slots  = new List<TimeOnly>();
        var slotStart = new TimeOnly(7, 0);
        var slotEnd   = new TimeOnly(19, 0);
        var slot      = slotStart;

        while (slot.AddMinutes(service.DurationMinutes) <= slotEnd)
        {
            var slotDateTime       = date.ToDateTime(slot, DateTimeKind.Utc);
            var slotEndDateTime    = slotDateTime.AddMinutes(service.DurationMinutes);

            if (slotDateTime < earliestBooking || slotDateTime > latestBooking)
            {
                slot = slot.AddMinutes(settings.AppointmentSlotMinutes);
                continue;
            }

            // Count how many bookings overlap this candidate slot
            int overlapping = booked.Count(b =>
                b.ScheduledAt < slotEndDateTime && b.EndsAt > slotDateTime);

            if (overlapping < settings.MaxConcurrentAppointments)
                slots.Add(slot);

            slot = slot.AddMinutes(settings.AppointmentSlotMinutes);
        }

        return slots;
    }
}
