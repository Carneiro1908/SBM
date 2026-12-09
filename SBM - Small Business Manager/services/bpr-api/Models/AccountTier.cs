namespace SBM.BprApi.Models;

public sealed class AccountTier
{
    public Guid OwnerUserId { get; set; }
    public string Tier { get; set; } = "basic";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed record AccountTierUsage(
    Guid OwnerUserId,
    string Tier,
    int Businesses,
    int BusinessLimit);

public sealed record SetAccountTierRequest(string Tier);
