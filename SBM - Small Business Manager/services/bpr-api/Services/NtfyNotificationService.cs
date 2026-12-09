// Services/NtfyNotificationService.cs
// Sends and schedules ntfy notifications.

using System.Net.Http.Headers;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public record ExpirationNotificationResult(
    bool NotificationSent,
    string Recipient,
    string MessageText,
    int ProductsExpiringCount,
    int LowStockItemsCount,
    string DeliveryStatus,
    string? DeliveryDetails = null
);

public interface INtfyNotificationService
{
    Task<NotificationLog> SendNotificationAsync(Guid bakeryId, string recipient, string message, string type = "expiration_alert", CancellationToken ct = default, string? alertKey = null);
    Task ScheduleAppointmentNotificationAsync(Appointment appointment, CancellationToken ct = default);
    Task<ExpirationNotificationResult> CheckAndSendExpirationNotificationsAsync(Guid bakeryId, CancellationToken ct = default);
    Task ProcessScheduledAlertsAsync(CancellationToken ct = default);
    Task<IEnumerable<NotificationLog>> GetNotificationLogsAsync(Guid bakeryId, CancellationToken ct = default);
}

public class NtfyNotificationService(
    BakeryDbContext db,
    IHttpClientFactory httpClientFactory,
    ILogger<NtfyNotificationService> logger,
    IDataProtectionProvider dataProtectionProvider) : INtfyNotificationService
{
    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector("SBM.BprApi.NtfyTopics.v1");

    public async Task ScheduleAppointmentNotificationAsync(Appointment appointment, CancellationToken ct = default)
    {
        var recipients = appointment.NotificationStaffIds.Select(id => $"staff:{id}").ToList();
        if (appointment.NotifyOwner || recipients.Count == 0) recipients.Add("owner");

        var bakery = await db.Bakeries.FindAsync([appointment.BakeryId], ct)
            ?? throw new ArgumentException("O negócio da marcação não foi encontrado.");
        var service = await db.Services.FirstOrDefaultAsync(
            s => s.Id == appointment.ServiceId && s.BakeryId == appointment.BakeryId, ct)
            ?? throw new ArgumentException("O serviço da marcação não foi encontrado.");

        var scheduledAtUtc = appointment.ScheduledAt.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(appointment.ScheduledAt, DateTimeKind.Utc)
            : appointment.ScheduledAt.ToUniversalTime();
        var reminderAtUtc = scheduledAtUtc.AddHours(-1);
        if (reminderAtUtc < DateTime.UtcNow)
            reminderAtUtc = DateTime.UtcNow;

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(bakery.Timezone);
        var localAppointmentTime = TimeZoneInfo.ConvertTimeFromUtc(scheduledAtUtc, timeZone);
        var message = $"Lembrete {bakery.Name}: tem {service.Name} marcado para " +
            $"{localAppointmentTime:dd/MM/yyyy 'às' HH:mm}.";

        foreach (var recipient in recipients)
        {
            db.NotificationLogs.Add(new NotificationLog
            {
                BakeryId = appointment.BakeryId,
                Recipient = recipient,
                MessageBody = message,
                Type = "appointment_reminder",
                Status = "scheduled",
                AlertKey = $"appointment-reminder:{appointment.Id}:{recipient}",
                SentAt = reminderAtUtc
            });
        }
    }

    public async Task<NotificationLog> SendNotificationAsync(
        Guid bakeryId, string recipient, string message, string type = "expiration_alert",
        CancellationToken ct = default, string? alertKey = null)
    {
        var settings = await db.BakerySettings.FindAsync([bakeryId], ct);
        var existingAlertLog = alertKey is null
            ? null
            : await db.NotificationLogs.FirstOrDefaultAsync(s => s.BakeryId == bakeryId && s.AlertKey == alertKey, ct);
        recipient = string.IsNullOrWhiteSpace(recipient) || recipient == "ntfy" ? "owner" : recipient;

        string status = "sent";
        string? failureReason = null;

        var client = httpClientFactory.CreateClient();

        try
        {
            var platformSettings = await db.PlatformNotificationSettings.FindAsync([1], ct);
            var serverUrl = platformSettings?.NtfyServerUrl?.TrimEnd('/') ?? "https://ntfy.sh";
            string? protectedTopic = recipient == "platform_admin"
                ? platformSettings?.BillingReminderTopicProtected
                : settings?.NtfyTopicProtected;
            if (recipient.StartsWith("staff:", StringComparison.Ordinal) && Guid.TryParse(recipient[6..], out var staffId))
                protectedTopic = await db.StaffMembers.Where(member => member.Id == staffId && member.BakeryId == bakeryId && member.IsActive)
                    .Select(member => member.NtfyTopicProtected).FirstOrDefaultAsync(ct);
            var topic = protectedTopic is { Length: > 0 } ? _protector.Unprotect(protectedTopic) : null;
            if (string.IsNullOrWhiteSpace(topic))
            {
                status = "failed_configuration";
                failureReason = "Configure o tópico ntfy do destinatário.";
            }
            else
            {
                var request = new HttpRequestMessage(HttpMethod.Post, $"{serverUrl}/{Uri.EscapeDataString(topic)}")
                {
                    Content = new StringContent(message, Encoding.UTF8, "text/plain")
                };
                request.Headers.TryAddWithoutValidation("Title", "SBM");
                var response = await client.SendAsync(request, ct);
                if (response.IsSuccessStatusCode)
                {
                    status = "accepted_ntfy";
                    logger.LogInformation("ntfy accepted notification for bakery {BakeryId}.", bakeryId);
                }
                else
                {
                    status = "failed_ntfy";
                    failureReason ??= $"ntfy devolveu HTTP {(int)response.StatusCode}.";
                    logger.LogWarning("ntfy notification failed with HTTP {StatusCode}.", (int)response.StatusCode);
                }
            }
        }
        catch (Exception ex)
        {
            status = "failed_exception";
            failureReason = "Falha no pedido ao ntfy.";
            logger.LogError("ntfy dispatch failed with exception type {ExceptionType}.", ex.GetType().Name);
        }

        var log = existingAlertLog ?? new NotificationLog { BakeryId = bakeryId, AlertKey = alertKey };
        log.Recipient = recipient;
        log.MessageBody = failureReason != null ? $"{message} | Result: {failureReason}" : message;
        log.Type = type;
        log.Status = status;
        log.SentAt = DateTime.UtcNow;
        if (existingAlertLog is null) db.NotificationLogs.Add(log);
        await db.SaveChangesAsync(ct);
        return log;
    }


    public async Task<ExpirationNotificationResult> CheckAndSendExpirationNotificationsAsync(
        Guid bakeryId, CancellationToken ct = default)
    {
        var bakery = await db.Bakeries.FindAsync([bakeryId], ct)
            ?? throw new ArgumentException("Bakery not found.");

        var settings = await db.BakerySettings.FindAsync([bakeryId], ct);
        const string recipient = "ntfy";
        if (string.IsNullOrWhiteSpace(settings?.NtfyTopicProtected))
            throw new ArgumentException("Configure o tópico ntfy nas definições desta empresa.");

        // Check low stock inventory.
        var lowStockItems = await db.InventoryItems
            .Where(i => i.BakeryId == bakeryId && i.Quantity <= i.MinQuantity)
            .ToListAsync(ct);

        int lowStockCount = lowStockItems.Count;

        if (lowStockCount == 0)
        {
            return new ExpirationNotificationResult(
                NotificationSent: false,
                Recipient: recipient,
                MessageText: "Nenhum insumo em stock crítico.",
                ProductsExpiringCount: 0,
                LowStockItemsCount: 0,
                DeliveryStatus: "no_action_needed"
            );
        }

        var msgText = $"[ALERTA {bakery.Name.ToUpper()}] {lowStockCount} insumo(s) em stock crítico. Aceda ao painel SBM para consultar o inventário.";

        var notificationLog = await SendNotificationAsync(bakeryId, recipient, msgText, "expiration_alert", ct);

        return new ExpirationNotificationResult(
            NotificationSent: notificationLog.Status == "accepted_ntfy",
            Recipient: recipient,
            MessageText: msgText,
            ProductsExpiringCount: 0,
            LowStockItemsCount: lowStockCount,
            DeliveryStatus: notificationLog.Status,
            DeliveryDetails: notificationLog.Status == "accepted_ntfy" ? null : notificationLog.MessageBody
        );
    }

    public async Task ProcessScheduledAlertsAsync(CancellationToken ct = default)
    {
        var nowUtc = DateTime.UtcNow;
        await ProcessAppointmentRemindersAsync(nowUtc, ct);

        var bakeries = await db.Bakeries
            .Where(b => b.IsActive)
            .Select(b => new { b.Id, b.Name, b.Timezone, b.BillingDueDate, DefaultRecipient = "ntfy" })
            .ToListAsync(ct);

        foreach (var bakery in bakeries)
        {
            TimeZoneInfo timeZone;
            try
            {
                timeZone = TimeZoneInfo.FindSystemTimeZoneById(bakery.Timezone);
            }
            catch (TimeZoneNotFoundException ex)
            {
                logger.LogError(ex, "Unknown timezone {Timezone} for bakery {BakeryId}; scheduled notification skipped.", bakery.Timezone, bakery.Id);
                continue;
            }
            catch (InvalidTimeZoneException ex)
            {
                logger.LogError(ex, "Invalid timezone {Timezone} for bakery {BakeryId}; scheduled notification skipped.", bakery.Timezone, bakery.Id);
                continue;
            }

            var localNow = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, timeZone);
            var localDate = DateOnly.FromDateTime(localNow);
            if (bakery.BillingDueDate is { } billingDue && DateOnly.FromDateTime(billingDue) <= localDate)
            {
                var dueDate = DateOnly.FromDateTime(billingDue);
                var dueLabel = dueDate == localDate ? "vence hoje" : $"venceu em {dueDate:dd/MM/yyyy}";
                await SendScheduledAlertOnceAsync(
                    bakery.Id, "platform_admin",
                    $"Cobrança da empresa {bakery.Name}: o pagamento {dueLabel}. Verifique o estado e faça a cobrança.",
                    "billing_due", $"billing-due:{dueDate:yyyy-MM-dd}", ct);
            }
            var lowStockItems = await db.InventoryItems
                .Where(i => i.BakeryId == bakery.Id && i.Quantity <= i.MinQuantity)
                .OrderBy(i => i.Name)
                .ToListAsync(ct);
            if (lowStockItems.Count > 0)
            {
                var key = $"low-stock:{localDate:yyyy-MM-dd}";
                await SendScheduledAlertOnceAsync(
                    bakery.Id, bakery.DefaultRecipient,
                    $"[ALERTA {bakery.Name}] {lowStockItems.Count} insumo(s) com stock baixo: " +
                    $"{string.Join(", ", lowStockItems.Take(5).Select(i => i.Name))}. Verifique o inventário.",
                    "low_stock", key, ct);
            }

            var tomorrow = localDate.AddDays(1);
            var expiringInventory = (await db.InventoryItems
                .Where(i => i.BakeryId == bakery.Id && i.IsActive && i.Quantity > 0 && i.ShelfLifeDays != null)
                .OrderBy(i => i.Name).ToListAsync(ct))
                .Where(i => DateOnly.FromDateTime(i.CreatedAt).AddDays(i.ShelfLifeDays!.Value) == tomorrow)
                .ToList();
            var expiringPlans = (await db.ProductionPlans.Include(p => p.Product)
                .Where(p => p.BakeryId == bakery.Id && p.Status == "done" && p.Product.ShelfLifeDays != null)
                .ToListAsync(ct))
                .Where(p => p.PlannedFor.AddDays(p.Product.ShelfLifeDays!.Value) == tomorrow)
                .ToList();
            if (expiringInventory.Count > 0 || expiringPlans.Count > 0)
            {
                var key = $"shelf-life:{tomorrow:yyyy-MM-dd}";
                var labels = expiringInventory.Select(i => i.Name)
                    .Concat(expiringPlans.Select(p => p.Product.Name)).Distinct().Take(8);
                await SendScheduledAlertOnceAsync(bakery.Id, bakery.DefaultRecipient,
                    $"[ALERTA {bakery.Name}] Validade amanhã: {string.Join(", ", labels)}. Verifique os insumos e produtos.",
                    "expiration_alert", key, ct);
            }

            var plans = await db.ProductionPlans
                .Include(p => p.Product)
                .Where(p => p.BakeryId == bakery.Id &&
                    (p.Status == "planned" || p.Status == "in_progress") &&
                    p.PlannedStartTime != null && p.FermentationDurationMinutes > 0)
                .ToListAsync(ct);

            foreach (var plan in plans)
            {
                var productionStart = plan.PlannedFor.ToDateTime(plan.PlannedStartTime!.Value);
                var fermentationEnd = productionStart.AddMinutes(plan.FermentationDurationMinutes!.Value);
                var recipients = plan.NotificationStaffIds.Select(id => $"staff:{id}").ToList();
                if (plan.NotifyOwner || recipients.Count == 0) recipients.Add("owner");
                await SendIfDueAsync(
                    bakery.Id, recipients, bakery.Name, productionStart,
                    $"production-start:{plan.Id}:{productionStart:yyyyMMddHHmm}", "production_start",
                    $"Está na hora de começar a produção de {plan.Product.Name}.", localNow, ct);
                await SendIfDueAsync(
                    bakery.Id, recipients, bakery.Name, fermentationEnd,
                    $"fermentation-end:{plan.Id}:{fermentationEnd:yyyyMMddHHmm}", "fermentation_end",
                    $"Terminou a fermentação de {plan.Product.Name}.", localNow, ct);
            }
        }
    }

    private async Task ProcessAppointmentRemindersAsync(DateTime nowUtc, CancellationToken ct)
    {
        var dueReminders = await db.NotificationLogs
            .Where(s => s.Type == "appointment_reminder" &&
                (s.Status == "scheduled" ||
                    (s.Status.StartsWith("failed") &&
                        s.Status != "failed_invalid_appointment" &&
                        s.SentAt <= nowUtc.AddMinutes(-15))) &&
                s.SentAt <= nowUtc)
            .OrderBy(s => s.SentAt)
            .ToListAsync(ct);

        foreach (var reminder in dueReminders)
        {
            var appointmentIdText = reminder.AlertKey?.Split(':').ElementAtOrDefault(1);
            if (!Guid.TryParse(appointmentIdText, out var appointmentId))
            {
                logger.LogError("Scheduled appointment notification {NotificationLogId} has an invalid appointment key.", reminder.Id);
                reminder.Status = "failed_invalid_appointment";
                await db.SaveChangesAsync(ct);
                continue;
            }

            var appointment = await db.Appointments.FirstOrDefaultAsync(
                a => a.Id == appointmentId && a.BakeryId == reminder.BakeryId, ct);
            if (appointment is null || appointment.Status is "cancelled" or "no_show")
            {
                reminder.Status = "cancelled";
                await db.SaveChangesAsync(ct);
                continue;
            }
            if (appointment.ScheduledAt <= nowUtc)
            {
                reminder.Status = "expired";
                await db.SaveChangesAsync(ct);
                continue;
            }

            var notificationLog = await SendNotificationAsync(
                reminder.BakeryId,
                reminder.Recipient,
                reminder.MessageBody.Split(" | Result: ", 2)[0],
                reminder.Type,
                ct,
                reminder.AlertKey);

            if (notificationLog.Status.StartsWith("accepted_", StringComparison.Ordinal) ||
                notificationLog.Status == "simulated")
            {
                appointment.ReminderSent = true;
                await db.SaveChangesAsync(ct);
            }
        }
    }

    private async Task SendIfDueAsync(
        Guid bakeryId, IReadOnlyCollection<string> recipients, string bakeryName, DateTime dueLocal,
        string alertKey, string type, string message, DateTime localNow, CancellationToken ct)
    {
        if (dueLocal > localNow || dueLocal <= localNow.AddMinutes(-5))
            return;

        var body = $"[ALERTA {bakeryName}] {message}";
        foreach (var recipient in recipients)
            await SendScheduledAlertOnceAsync(bakeryId, recipient, body, type, $"{alertKey}:{recipient}", ct);
    }

    private async Task SendScheduledAlertOnceAsync(
        Guid bakeryId, string recipient, string message, string type, string alertKey, CancellationToken ct)
    {
        var priorAlert = await db.NotificationLogs.FirstOrDefaultAsync(
            s => s.BakeryId == bakeryId && s.AlertKey == alertKey, ct);
        if (priorAlert is not null)
        {
            var wasAccepted = priorAlert.Status.StartsWith("accepted_", StringComparison.Ordinal) ||
                priorAlert.Status == "simulated";
            if (wasAccepted || priorAlert.SentAt > DateTime.UtcNow.AddMinutes(-15))
                return;
        }

        await SendNotificationAsync(bakeryId, recipient, message, type, ct, alertKey);
    }

    public async Task<IEnumerable<NotificationLog>> GetNotificationLogsAsync(Guid bakeryId, CancellationToken ct = default)
        => await db.NotificationLogs
            .Where(s => s.BakeryId == bakeryId)
            .OrderByDescending(s => s.SentAt)
            .ToListAsync(ct);
}
