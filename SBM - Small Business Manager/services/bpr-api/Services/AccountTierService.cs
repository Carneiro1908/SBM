using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public interface IAccountTierService
{
    Task<IReadOnlyList<AccountTierDefinition>> GetDefinitionsAsync(CancellationToken ct = default);
    Task<bool> SaveDefinitionAsync(SaveAccountTierDefinitionRequest request, bool create, CancellationToken ct = default);
    Task<bool> DeleteDefinitionAsync(string code, CancellationToken ct = default);
    Task<bool> IsTierSupportedAsync(string code, CancellationToken ct = default);
    Task<AccountTierUsage> GetUsageAsync(Guid ownerUserId, CancellationToken ct = default);
    Task<IReadOnlyList<AccountTierUsage>> GetUsageBatchAsync(
        IReadOnlyCollection<Guid> ownerUserIds, CancellationToken ct = default);
    Task<IReadOnlyList<AccountTierUsage>> GetAllUsageAsync(CancellationToken ct = default);
    Task SetTierAsync(Guid ownerUserId, string tier, CancellationToken ct = default);
    Task<bool> CanCreateBusinessAsync(Guid ownerUserId, CancellationToken ct = default);
}

public sealed class AccountTierService(BakeryDbContext db) : IAccountTierService
{
    public async Task<IReadOnlyList<AccountTierDefinition>> GetDefinitionsAsync(CancellationToken ct = default)
        => await db.AccountTierDefinitions.AsNoTracking()
            .OrderBy(tier => tier.Name).ToListAsync(ct);

    public async Task<bool> IsTierSupportedAsync(string code, CancellationToken ct = default)
        => await db.AccountTierDefinitions.AnyAsync(tier => tier.Code == code, ct);

    public async Task<bool> DeleteDefinitionAsync(string code, CancellationToken ct = default)
    {
        if (await db.AccountTiers.AnyAsync(plan => plan.Tier == code, ct))
            return false;
        var definition = await db.AccountTierDefinitions.FirstOrDefaultAsync(tier => tier.Code == code, ct);
        if (definition is null)
            return false;
        db.AccountTierDefinitions.Remove(definition);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<bool> SaveDefinitionAsync(
        SaveAccountTierDefinitionRequest request, bool create, CancellationToken ct = default)
    {
        var definition = await db.AccountTierDefinitions
            .FirstOrDefaultAsync(tier => tier.Code == request.Code, ct);
        if (create && definition is not null || !create && definition is null)
            return false;
        if (definition is null)
        {
            definition = new AccountTierDefinition { Code = request.Code };
            db.AccountTierDefinitions.Add(definition);
        }
        definition.Name = request.Name.Trim();
        definition.Classification = request.Classification;
        definition.BusinessLimit = request.BusinessLimit;
        definition.UserLimit = request.UserLimit;
        definition.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<AccountTierUsage> GetUsageAsync(Guid ownerUserId, CancellationToken ct = default)
        => (await GetUsageBatchAsync([ownerUserId], ct)).Single();

    public async Task<IReadOnlyList<AccountTierUsage>> GetUsageBatchAsync(
        IReadOnlyCollection<Guid> ownerUserIds, CancellationToken ct = default)
    {
        var ids = ownerUserIds.Distinct().ToArray();
        if (ids.Length == 0)
            return [];

        var tiers = await db.AccountTiers.AsNoTracking()
            .Where(item => ids.Contains(item.OwnerUserId))
            .ToDictionaryAsync(item => item.OwnerUserId, item => item.Tier, ct);
        var definitions = await db.AccountTierDefinitions.AsNoTracking()
            .ToDictionaryAsync(item => item.Code, ct);
        var businesses = await db.Bakeries.AsNoTracking()
            .Where(bakery => ids.Contains(bakery.OwnerUserId))
            .Select(bakery => new { bakery.OwnerUserId, bakery.Id, bakery.IsActive })
            .ToListAsync(ct);

        return ids.Select(ownerUserId =>
        {
            var tier = tiers.GetValueOrDefault(ownerUserId, "basic");
            definitions.TryGetValue(tier, out var definition);
            return new AccountTierUsage(
                ownerUserId,
                tier,
                businesses.Count(bakery => bakery.OwnerUserId == ownerUserId && bakery.IsActive),
                definition?.BusinessLimit ?? 1);
        }).ToArray();
    }

    public async Task<IReadOnlyList<AccountTierUsage>> GetAllUsageAsync(CancellationToken ct = default)
    {
        var accountPlans = await db.AccountTiers.AsNoTracking().ToListAsync(ct);
        return await GetUsageBatchAsync(accountPlans.Select(plan => plan.OwnerUserId).ToArray(), ct);
    }

    public async Task SetTierAsync(Guid ownerUserId, string tier, CancellationToken ct = default)
    {
        if (!await IsTierSupportedAsync(tier, ct))
            throw new ArgumentException("The selected tier does not exist.", nameof(tier));
        var plan = await db.AccountTiers.FirstOrDefaultAsync(
            item => item.OwnerUserId == ownerUserId, ct);
        if (plan is null)
        {
            db.AccountTiers.Add(new AccountTier
            {
                OwnerUserId = ownerUserId,
                Tier = tier,
                UpdatedAt = DateTime.UtcNow
            });
        }
        else
        {
            plan.Tier = tier;
            plan.UpdatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> CanCreateBusinessAsync(Guid ownerUserId, CancellationToken ct = default)
    {
        var usage = await GetUsageAsync(ownerUserId, ct);
        return usage.Businesses < usage.BusinessLimit;
    }

}
