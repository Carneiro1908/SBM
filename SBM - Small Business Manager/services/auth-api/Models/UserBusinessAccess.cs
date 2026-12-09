// Models/UserBusinessAccess.cs
// Links a user to a specific business type with a role.

namespace SBM.AuthApi.Models;

public class UserBusinessAccess
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public int BusinessTypeId { get; set; }
    public int RoleId { get; set; }

    /// <summary>
    /// The ID of the specific store/shop in the target business database.
    /// Null means this access applies globally to the business type.
    /// </summary>
    public Guid? BusinessEntityId { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime GrantedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public User User { get; set; } = null!;
    public BusinessType BusinessType { get; set; } = null!;
    public Role Role { get; set; } = null!;
}
