// Models/NotificationLog.cs
// Audit log for scheduled and sent ntfy notifications.

namespace SBM.BprApi.Models;

public class NotificationLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public string Recipient { get; set; } = string.Empty;
    public string MessageBody { get; set; } = string.Empty;

    /// <summary>
    /// Type: expiration_alert, low_stock, order_status, appointment_reminder
    /// </summary>
    public string Type { get; set; } = "expiration_alert";
    public string Status { get; set; } = "sent"; // sent, failed, simulated
    public string? AlertKey { get; set; }
    public DateTime SentAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    public Bakery Bakery { get; set; } = null!;
}
