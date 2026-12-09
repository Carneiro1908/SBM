using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;
using SBM.BprApi.Models;
using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static partial class NtfyEndpoints
{
    private static readonly Regex TopicPattern = TopicRegex();

    public static void MapNtfyEndpoints(this WebApplication app)
    {
        var protector = app.Services.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("SBM.BprApi.NtfyTopics.v1");
        var admin = app.MapGroup("/api/admin/notifications/ntfy")
            .RequireAuthorization("admin").WithTags("ntfy");
        admin.MapGet("/settings", async (BakeryDbContext db, CancellationToken ct) =>
        {
            var row = await db.PlatformNotificationSettings.FindAsync([1], ct);
            return Results.Ok(new
            {
                serverUrl = row?.NtfyServerUrl ?? "https://ntfy.sh",
                isBillingRecipientConfigured = !string.IsNullOrWhiteSpace(row?.BillingReminderTopicProtected)
            });
        });
        admin.MapPut("/settings", async (NtfyAdminSettingsRequest request, BakeryDbContext db, CancellationToken ct) =>
        {
            var serverUrl = request.ServerUrl?.Trim().TrimEnd('/');
            if (!Uri.TryCreate(serverUrl, UriKind.Absolute, out var serverUri) ||
                (serverUri.Scheme != Uri.UriSchemeHttps && serverUri.Scheme != Uri.UriSchemeHttp))
                return Results.BadRequest(new { error = "Indique um endereço HTTP ou HTTPS válido para o servidor ntfy." });
            var billingTopic = request.BillingReminderTopic?.Trim();
            if (!IsValidTopic(billingTopic))
                return Results.BadRequest(new { error = "Indique um tópico ntfy válido (1 a 64 caracteres: letras, números, _ ou -)." });

            var row = await db.PlatformNotificationSettings.FindAsync([1], ct);
            if (row is null) { row = new PlatformNotificationSettings { Id = 1 }; db.PlatformNotificationSettings.Add(row); }
            row.NtfyServerUrl = serverUrl!;
            row.BillingReminderTopicProtected = protector.Protect(billingTopic!);
            row.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { serverUrl = row.NtfyServerUrl, isBillingRecipientConfigured = true });
        });

        var tenant = app.MapGroup("/api/bpr/{businessId:guid}/notifications/ntfy")
            .RequireAuthorization().WithTags("ntfy");
        tenant.MapGet("/settings", async (Guid businessId, BakeryDbContext db, CancellationToken ct) =>
        {
            var row = await db.BakerySettings.FindAsync([businessId], ct);
            return Results.Ok(new { isConfigured = !string.IsNullOrWhiteSpace(row?.NtfyTopicProtected) });
        });
        tenant.MapPut("/settings", async (Guid businessId, NtfyTopicRequest request, BakeryDbContext db, CancellationToken ct) =>
        {
            var topic = request.Topic?.Trim();
            if (!IsValidTopic(topic))
                return Results.BadRequest(new { error = "Indique um tópico ntfy válido (1 a 64 caracteres: letras, números, _ ou -)." });
            var row = await db.BakerySettings.FindAsync([businessId], ct);
            if (row is null) { row = new BakerySettings { BakeryId = businessId }; db.BakerySettings.Add(row); }
            row.NtfyTopicProtected = protector.Protect(topic!);
            row.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { isConfigured = true });
        });
        tenant.MapPost("/test", async (Guid businessId, INtfyNotificationService service, CancellationToken ct) =>
        {
            var log = await service.SendNotificationAsync(businessId, "ntfy", "SBM: notificações ntfy configuradas com sucesso.", "test", ct);
            return log.Status == "accepted_ntfy"
                ? Results.Ok(new { accepted = true, status = log.Status })
                : Results.BadRequest(new { accepted = false, status = log.Status, error = log.MessageBody });
        });
    }

    private static bool IsValidTopic(string? topic) => topic is { Length: >= 1 and <= 64 } && TopicPattern.IsMatch(topic);

    [GeneratedRegex("^[A-Za-z0-9_-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex TopicRegex();
}

public sealed record NtfyAdminSettingsRequest(string? ServerUrl, string? BillingReminderTopic);
public sealed record NtfyTopicRequest(string? Topic);
