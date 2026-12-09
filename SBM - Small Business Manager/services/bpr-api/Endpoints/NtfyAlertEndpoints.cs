using SBM.BprApi.Services;

namespace SBM.BprApi.Endpoints;

public static class NtfyAlertEndpoints
{
    public static void MapNtfyAlertEndpoints(this WebApplication app)
    {
        var tenant = app.MapGroup("/api/bpr/{businessId:guid}/notifications/ntfy")
            .RequireAuthorization().WithTags("ntfy");

        tenant.MapPost("/alerts/check", async (
            Guid businessId, INtfyNotificationService service, CancellationToken ct) =>
        {
            try
            {
                return Results.Ok(await service.CheckAndSendExpirationNotificationsAsync(businessId, ct: ct));
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(new { error = ex.Message });
            }
        });

        tenant.MapGet("/logs", async (
            Guid businessId, INtfyNotificationService service, CancellationToken ct) =>
                Results.Ok(await service.GetNotificationLogsAsync(businessId, ct)));
    }
}
