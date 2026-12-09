// Models/StaffMember.cs

namespace SBM.BprApi.Models;

public class StaffMember
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BakeryId { get; set; }
    public Guid UserId { get; set; }       // references users.id in auth DB
    public string DisplayName { get; set; } = string.Empty;
    public string Role { get; set; } = "baker";   // baker, cashier, manager
    public string? Bio { get; set; }
    public string? AvatarUrl { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public decimal? Salary { get; set; }
    public string? NtfyTopicProtected { get; set; }
    public bool IsActive { get; set; } = true;
    public DateOnly? HiredAt { get; set; }
    public DateOnly? TerminatedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public Bakery Bakery { get; set; } = null!;
    public ICollection<Appointment> Appointments { get; set; } = [];
}
