// Models/Role.cs
// Defines user roles within a business context.

namespace SBM.AuthApi.Models;

public class Role
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    // Navigation property
    public ICollection<UserBusinessAccess> UserAccesses { get; set; } = [];
}
