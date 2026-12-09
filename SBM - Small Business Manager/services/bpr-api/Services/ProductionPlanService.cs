// Services/ProductionPlanService.cs

using Microsoft.EntityFrameworkCore;
using System.Data;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public interface IProductionPlanService
{
    Task<IEnumerable<ProductionPlan>> GetByBakeryAsync(Guid bakeryId, DateOnly? date, CancellationToken ct = default);
    Task<ProductionPlan?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<ProductionPlan?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
    Task<ProductionPlan> CreateAsync(ProductionPlan plan, CancellationToken ct = default);
    Task<ProductionPlan?> UpdateAsync(Guid id, ProductionPlan updated, CancellationToken ct = default);
    Task<ProductionPlan?> UpdateAsync(Guid bakeryId, Guid id, ProductionPlan updated, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid bakeryId, Guid id, CancellationToken ct = default);
}

public class ProductionPlanService(BakeryDbContext db) : IProductionPlanService
{
    public async Task<IEnumerable<ProductionPlan>> GetByBakeryAsync(
        Guid bakeryId, DateOnly? date, CancellationToken ct = default)
    {
        var query = db.ProductionPlans
            .Include(p => p.Product)
            .Where(p => p.BakeryId == bakeryId);

        if (date.HasValue)
            query = query.Where(p => p.PlannedFor == date.Value);

        return await query.OrderBy(p => p.PlannedFor).ThenBy(p => p.Shift).ToListAsync(ct);
    }

    public async Task<ProductionPlan?> GetByIdAsync(Guid id, CancellationToken ct = default)
        => await db.ProductionPlans.Include(p => p.Product).FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task<ProductionPlan?> GetByIdAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
        => await db.ProductionPlans.Include(p => p.Product)
            .FirstOrDefaultAsync(p => p.Id == id && p.BakeryId == bakeryId, ct);

    public async Task<ProductionPlan> CreateAsync(ProductionPlan plan, CancellationToken ct = default)
    {
        Validate(plan);
        await ValidateNotificationRecipientsAsync(plan, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        if (!await db.Products.AnyAsync(product =>
                product.Id == plan.ProductId && product.BakeryId == plan.BakeryId, ct))
            throw new ArgumentException("The product does not belong to this business.");
        await ValidateSelectedIngredientsAsync(plan.BakeryId, plan.StartDeductions, ct);

        plan.Bakery = null!;
        plan.Product = null!;
        if (plan.Status == "done")
            await DeductRecipeIngredientsAsync(plan.BakeryId, plan.ProductId, plan.ProducedQty ?? plan.PlannedQty, plan.Id, ct);
        db.ProductionPlans.Add(plan);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return (await GetByIdAsync(plan.BakeryId, plan.Id, ct))!;
    }

    public async Task<ProductionPlan?> UpdateAsync(Guid id, ProductionPlan updated, CancellationToken ct = default)
        => await UpdateAsyncCore(null, id, updated, ct);

    public async Task<ProductionPlan?> UpdateAsync(Guid bakeryId, Guid id, ProductionPlan updated, CancellationToken ct = default)
        => await UpdateAsyncCore(bakeryId, id, updated, ct);

    private async Task<ProductionPlan?> UpdateAsyncCore(Guid? bakeryId, Guid id, ProductionPlan updated, CancellationToken ct)
    {
        Validate(updated);
        await ValidateNotificationRecipientsAsync(updated, ct);
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var existing = await db.ProductionPlans.FirstOrDefaultAsync(
            plan => plan.Id == id && (!bakeryId.HasValue || plan.BakeryId == bakeryId), ct);
        if (existing is null) return null;
        if (!CanTransition(existing.Status, updated.Status))
            throw new ArgumentException("The production plan cannot move back to an earlier status.");

        if (existing.Status == "done" && existing.ProducedQty != updated.ProducedQty)
            throw new ArgumentException("A quantidade de uma produção concluída não pode ser alterada.");

        var shouldDeductRecipe = existing.Status != "done" && updated.Status == "done";

        var previousStatus = existing.Status;
        var changed = await db.ProductionPlans
            .Where(plan => plan.Id == id &&
                (!bakeryId.HasValue || plan.BakeryId == bakeryId) &&
                plan.Status == previousStatus)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(plan => plan.PlannedFor, updated.PlannedFor)
                .SetProperty(plan => plan.Shift, updated.Shift)
                .SetProperty(plan => plan.PlannedStartTime, updated.PlannedStartTime)
                .SetProperty(plan => plan.FermentationDurationMinutes, updated.FermentationDurationMinutes)
                .SetProperty(plan => plan.PlannedQty, updated.PlannedQty)
                .SetProperty(plan => plan.ProducedQty, updated.ProducedQty)
                .SetProperty(plan => plan.Status, updated.Status)
                .SetProperty(plan => plan.Notes, updated.Notes)
                .SetProperty(plan => plan.NotificationStaffIds, updated.NotificationStaffIds)
                .SetProperty(plan => plan.NotifyOwner, updated.NotifyOwner)
                .SetProperty(plan => plan.UpdatedAt, DateTime.UtcNow), ct);
        if (changed != 1)
            throw new SBM.BprApi.Middleware.DomainConflictException("The production plan changed during this update. Reload it and try again.");

        if (shouldDeductRecipe)
            await DeductRecipeIngredientsAsync(existing.BakeryId, existing.ProductId,
                updated.ProducedQty ?? updated.PlannedQty, existing.Id, ct);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        db.Entry(existing).State = EntityState.Detached;
        return bakeryId.HasValue
            ? await GetByIdAsync(bakeryId.Value, id, ct)
            : await GetByIdAsync(id, ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
        => await DeleteAsyncCore(null, id, ct);

    public async Task<bool> DeleteAsync(Guid bakeryId, Guid id, CancellationToken ct = default)
        => await DeleteAsyncCore(bakeryId, id, ct);

    private async Task<bool> DeleteAsyncCore(Guid? bakeryId, Guid id, CancellationToken ct)
    {
        var plan = await db.ProductionPlans.FirstOrDefaultAsync(
            item => item.Id == id && (!bakeryId.HasValue || item.BakeryId == bakeryId), ct);
        if (plan is null) return false;

        db.ProductionPlans.Remove(plan);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static void Validate(ProductionPlan plan)
    {
        if (plan.PlannedQty <= 0 || plan.ProducedQty < 0 ||
            plan.Status is not ("planned" or "in_progress" or "done" or "cancelled"))
            throw new ArgumentException("Production quantity or status is invalid.");
    }

    private async Task ValidateNotificationRecipientsAsync(ProductionPlan plan, CancellationToken ct)
    {
        if (plan.NotificationStaffIds.Distinct().Count() != plan.NotificationStaffIds.Count)
            throw new ArgumentException("A lista de funcionários destinatários contém duplicados.");
        if (plan.NotificationStaffIds.Count == 0) return;
        var count = await db.StaffMembers.CountAsync(staff => staff.BakeryId == plan.BakeryId && staff.IsActive && plan.NotificationStaffIds.Contains(staff.Id), ct);
        if (count != plan.NotificationStaffIds.Count)
            throw new ArgumentException("Selecione apenas funcionários ativos desta empresa.");
    }

    private static bool CanTransition(string current, string next) => current switch
    {
        "planned" => next is "planned" or "in_progress" or "done" or "cancelled",
        "in_progress" => next is "in_progress" or "done" or "cancelled",
        "done" => next == "done",
        "cancelled" => next == "cancelled",
        _ => false
    };

    private async Task DeductRecipeIngredientsAsync(Guid bakeryId, Guid productId, decimal producedQuantity, Guid planId, CancellationToken ct)
    {
        if (producedQuantity <= 0) throw new ArgumentException("A quantidade produzida deve ser maior que zero.");
        var recipe = await db.RecipeIngredients.AsNoTracking()
            .Where(item => item.ProductId == productId && item.Product.BakeryId == bakeryId)
            .Select(item => new { item.InventoryItemId, Quantity = item.QuantityPerUnit * producedQuantity })
            .ToListAsync(ct);
        foreach (var line in recipe)
        {
            var now = DateTime.UtcNow;
            var changed = await db.InventoryItems
                .Where(item => item.Id == line.InventoryItemId && item.BakeryId == bakeryId && item.IsActive && item.Quantity >= line.Quantity)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.Quantity, item => item.Quantity - line.Quantity)
                    .SetProperty(item => item.UpdatedAt, now), ct);
            if (changed != 1)
                throw new SBM.BprApi.Middleware.DomainConflictException("Stock insuficiente para concluir a produção. Verifique os insumos da ficha técnica.");
            db.InventoryMovements.Add(new InventoryMovement
            {
                InventoryItemId = line.InventoryItemId,
                MovementType = "usage",
                Quantity = -line.Quantity,
                Reference = $"ProductionPlan #{planId}",
                Notes = $"Consumo automático da ficha técnica ({producedQuantity} unidades produzidas)."
            });
        }
    }

    private async Task DeductSelectedIngredientsAsync(
        Guid bakeryId, IReadOnlyCollection<ProductionInventoryDeduction> deductions, Guid planId, CancellationToken ct)
    {
        if (deductions.Any(item => item.Quantity <= 0) ||
            deductions.Select(item => item.InventoryItemId).Distinct().Count() != deductions.Count)
            throw new ArgumentException("Indique insumos únicos e quantidades maiores que zero.");

        foreach (var deduction in deductions)
        {
            var now = DateTime.UtcNow;
            var updated = await db.InventoryItems
                .Where(item => item.Id == deduction.InventoryItemId && item.BakeryId == bakeryId &&
                    item.IsActive && item.Quantity >= deduction.Quantity)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.Quantity, item => item.Quantity - deduction.Quantity)
                    .SetProperty(item => item.UpdatedAt, now), ct);
            if (updated != 1)
                throw new SBM.BprApi.Middleware.DomainConflictException("Insumo inexistente ou quantidade superior ao stock disponível.");

            db.InventoryMovements.Add(new InventoryMovement
            {
                InventoryItemId = deduction.InventoryItemId,
                MovementType = "usage",
                Quantity = -deduction.Quantity,
                Reference = $"ProductionPlan #{planId}",
                Notes = $"Redução manual ao iniciar a produção {planId}."
            });
        }
    }

    private async Task ValidateSelectedIngredientsAsync(
        Guid bakeryId, IReadOnlyCollection<ProductionInventoryDeduction>? deductions, CancellationToken ct)
    {
        if (deductions is null || deductions.Count == 0) return;
        if (deductions.Any(item => item.InventoryItemId == Guid.Empty || item.Quantity <= 0) ||
            deductions.Select(item => item.InventoryItemId).Distinct().Count() != deductions.Count)
            throw new ArgumentException("Indique insumos únicos e quantidades maiores que zero.");

        var ids = deductions.Select(item => item.InventoryItemId).ToArray();
        var validCount = await db.InventoryItems.CountAsync(item =>
            item.BakeryId == bakeryId && item.IsActive && ids.Contains(item.Id), ct);
        if (validCount != ids.Length)
            throw new ArgumentException("Selecione apenas insumos ativos deste negócio.");
    }
}
