// Models/BusinessType.cs
// Registry of all business types supported by the platform.

namespace SBM.AuthApi.Models;

public class BusinessType
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;       // e.g. "bakery"
    public string Name { get; set; } = string.Empty;       // e.g. "Bakery"
    public string? Icon { get; set; }
    public string? ApiBaseUrl { get; set; }                // internal Docker URL
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    public ICollection<UserBusinessAccess> UserAccesses { get; set; } = [];
}
