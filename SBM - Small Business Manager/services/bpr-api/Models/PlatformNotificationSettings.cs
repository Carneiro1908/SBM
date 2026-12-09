namespace SBM.BprApi.Models;

public sealed class PlatformNotificationSettings
{
    public int Id { get; set; } = 1;
    public string NtfyServerUrl { get; set; } = "https://ntfy.sh";
    public string? BillingReminderTopicProtected { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
