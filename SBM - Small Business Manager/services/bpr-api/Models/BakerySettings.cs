// Models/BakerySettings.cs

using System.Text.Json;
using System.Text.Json.Serialization;

namespace SBM.BprApi.Models;

public class BakerySettings
{
    public Guid BakeryId { get; set; }
    public JsonDocument WorkingHours { get; set; } = JsonDocument.Parse("{}");
    public int AppointmentSlotMinutes { get; set; } = 30;
    public int MaxConcurrentAppointments { get; set; } = 1;
    public int BookingWindowDays { get; set; } = 30;
    public int MinNoticeHours { get; set; } = 1;
    public bool OnlineBookingEnabled { get; set; } = true;
    public string? CancellationPolicy { get; set; }
    // ntfy topics are stored encrypted and never returned by settings reads.
    [JsonIgnore]
    public string? NtfyTopicProtected { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    public Bakery Bakery { get; set; } = null!;
}
