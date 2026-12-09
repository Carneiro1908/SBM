using System.ComponentModel.DataAnnotations.Schema;

// Models/Appointment.cs and Models/Service.cs

namespace SBM.BprApi.Models;

/// <summary>
/// A bookable service offered by the bakery (e.g., custom cake consultation, baking class).
/// </summary>
public class Service
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal? Price { get; set; }
    public int DurationMinutes { get; set; } = 60;
    public bool IsOnline { get; set; } = true;
    public string Color { get; set; } = "#4A90D9";   // calendar color
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Bakery Bakery { get; set; } = null!;
    public ICollection<Appointment> Appointments { get; set; } = [];
}

/// <summary>
/// A customer appointment for a bakery service.
/// </summary>
public class Appointment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public Guid ServiceId { get; set; }
    public Guid CustomerId { get; set; }
    public Guid? StaffMemberId { get; set; }
    public DateTime ScheduledAt { get; set; }
    public DateTime EndsAt { get; set; }

    /// <summary>
    /// Status values: pending, confirmed, in_progress, completed, cancelled, no_show
    /// </summary>
    public string Status { get; set; } = "pending";
    public string? Notes { get; set; }            // internal staff notes
    public string? CustomerNotes { get; set; }    // submitted by the customer
    public string? CancellationReason { get; set; }
    public bool ReminderSent { get; set; } = false;
    public List<Guid> NotificationStaffIds { get; set; } = [];
    public bool NotifyOwner { get; set; }
    [NotMapped]
    public bool SendReminderNotification { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Bakery Bakery { get; set; } = null!;
    public Service Service { get; set; } = null!;
    public Customer Customer { get; set; } = null!;
    public StaffMember? StaffMember { get; set; }
}
