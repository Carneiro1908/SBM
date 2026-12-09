namespace SBM.AuthApi.Models;

public sealed class AccountTierDefinition
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Classification { get; set; } = "commercial";
    public int BusinessLimit { get; set; }
    public int UserLimit { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
