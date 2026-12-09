// Services/FinancialService.cs

using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public record FinancialSummary(
    decimal TotalIncome,
    decimal TotalExpenses,
    decimal NetProfit,
    int TransactionCount
);

public record PosSaleImportLine(
    Guid ProductId,
    decimal Quantity,
    decimal Amount,
    DateOnly TransactionDate,
    string? PaymentMethod
);

public record PosSaleImportRequest(string ImportId, IReadOnlyList<PosSaleImportLine> Lines);

public record PosSaleImportResult(
    int LinesImported,
    decimal TotalRevenue,
    decimal TotalCost,
    decimal GrossProfit
);

public interface IFinancialService
{
    Task<IEnumerable<FinancialTransaction>> GetByBakeryAsync(Guid bakeryId, DateOnly? from, DateOnly? to, CancellationToken ct = default);
    Task<FinancialTransaction> CreateAsync(FinancialTransaction transaction, CancellationToken ct = default);
    Task<FinancialTransaction?> UpdateAsync(Guid bakeryId, Guid transactionId, FinancialTransaction changes, CancellationToken ct = default);
    Task<bool> DeleteAsync(Guid bakeryId, Guid transactionId, CancellationToken ct = default);
    Task<FinancialSummary> GetSummaryAsync(Guid bakeryId, DateOnly from, DateOnly to, CancellationToken ct = default);
    Task<PosSaleImportResult> ImportPosSalesAsync(Guid bakeryId, PosSaleImportRequest request, CancellationToken ct = default);
}

public class FinancialService(BakeryDbContext db) : IFinancialService
{
    public async Task<FinancialTransaction?> UpdateAsync(Guid bakeryId, Guid transactionId, FinancialTransaction changes, CancellationToken ct = default)
    {
        var current = await db.FinancialTransactions.FirstOrDefaultAsync(t => t.BakeryId == bakeryId && t.Id == transactionId, ct);
        if (current is null) return null;
        if (current.Reference?.StartsWith("cash-close:") == true || current.Reference?.StartsWith("pos-import:") == true)
            throw new ArgumentException("Movimentos importados devem ser corrigidos através da remoção do respetivo fecho/importação.");
        ValidateChanges(changes);
        current.Type = changes.Type;
        current.Amount = changes.Amount;
        current.Description = changes.Description;
        current.Category = changes.Category;
        current.TransactionDate = changes.TransactionDate;
        current.PaymentMethod = changes.PaymentMethod;
        current.Reference = changes.Reference;
        await db.SaveChangesAsync(ct);
        return current;
    }

    public async Task<bool> DeleteAsync(Guid bakeryId, Guid transactionId, CancellationToken ct = default)
    {
        var current = await db.FinancialTransactions.FirstOrDefaultAsync(t => t.BakeryId == bakeryId && t.Id == transactionId, ct);
        if (current is null) return false;
        if (current.Reference?.StartsWith("cash-close:") == true || current.Reference?.StartsWith("pos-import:") == true)
            throw new ArgumentException("Movimentos importados devem ser desfeitos através da remoção do respetivo fecho/importação.");
        db.FinancialTransactions.Remove(current);
        await db.SaveChangesAsync(ct);
        return true;
    }

    private static void ValidateChanges(FinancialTransaction transaction)
    {
        if (transaction.Type is not ("income" or "expense") || transaction.Amount <= 0)
            throw new ArgumentException("Indique um tipo válido e um valor maior que zero.");
        if (transaction.Description?.Length > 500 || transaction.Category?.Length > 100 || transaction.Reference?.Length > 200 || transaction.PaymentMethod?.Length > 50)
            throw new ArgumentException("Um dos campos de texto excede o limite permitido.");
        if (transaction.PaymentMethod is not (null or "cash" or "card" or "transfer" or "mbway"))
            throw new ArgumentException("Método de pagamento inválido.");
    }
    public async Task<IEnumerable<FinancialTransaction>> GetByBakeryAsync(
        Guid bakeryId, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        var query = db.FinancialTransactions.Where(t => t.BakeryId == bakeryId);

        if (from.HasValue) query = query.Where(t => t.TransactionDate >= from.Value);
        if (to.HasValue)   query = query.Where(t => t.TransactionDate <= to.Value);

        return await query.OrderByDescending(t => t.TransactionDate).ToListAsync(ct);
    }

    public async Task<FinancialTransaction> CreateAsync(
        FinancialTransaction transaction, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if (transaction.Type is not ("income" or "expense"))
            throw new ArgumentException("O tipo da transação tem de ser income ou expense.");
        if (transaction.Amount <= 0)
            throw new ArgumentException("O valor da transação tem de ser maior que zero.");
        if (transaction.Description?.Length > 500 || transaction.Category?.Length > 100 ||
            transaction.Reference?.Length > 200 || transaction.PaymentMethod?.Length > 50)
            throw new ArgumentException("Um dos campos de texto da transação excede o limite permitido.");
        if (transaction.PaymentMethod is not (null or "cash" or "card" or "transfer" or "mbway"))
            throw new ArgumentException("Método de pagamento inválido.");
        if (transaction.OrderId.HasValue && !await db.Orders.AnyAsync(order =>
                order.Id == transaction.OrderId && order.BakeryId == transaction.BakeryId, ct))
            throw new ArgumentException("A encomenda não pertence a este negócio.");

        transaction.Bakery = null!;
        transaction.Order = null;
        db.FinancialTransactions.Add(transaction);
        await db.SaveChangesAsync(ct);
        return transaction;
    }

    public async Task<FinancialSummary> GetSummaryAsync(
        Guid bakeryId, DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var transactions = await db.FinancialTransactions
            .Where(t => t.BakeryId == bakeryId && t.TransactionDate >= from && t.TransactionDate <= to)
            .ToListAsync(ct);

        var totalIncome   = transactions.Where(t => t.Type == "income").Sum(t => t.Amount);
        var totalExpenses = transactions.Where(t => t.Type == "expense").Sum(t => t.Amount);

        return new FinancialSummary(
            TotalIncome:      totalIncome,
            TotalExpenses:    totalExpenses,
            NetProfit:        totalIncome - totalExpenses,
            TransactionCount: transactions.Count
        );
    }

    public async Task<PosSaleImportResult> ImportPosSalesAsync(
        Guid bakeryId, PosSaleImportRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Lines is null || request.Lines.Count == 0 || request.Lines.Count > 5000 ||
            request.Lines.Any(line => line is null))
            throw new ArgumentException("A importação deve conter entre 1 e 5000 linhas de venda.");
        if (string.IsNullOrWhiteSpace(request.ImportId) || request.ImportId.Length is < 16 or > 128 ||
            request.ImportId.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
            throw new ArgumentException("Identificador de importação inválido.");

        var importReference = $"pos-import:{request.ImportId}";

        if (request.Lines.Any(line =>
                line.ProductId == Guid.Empty ||
                line.Quantity <= 0 ||
                line.Amount <= 0 ||
                line.PaymentMethod is not (null or "cash" or "card" or "transfer" or "mbway")))
            throw new ArgumentException(
                "Cada venda tem de indicar um produto, quantidade e valor positivos e um método de pagamento suportado.");

        var productIds = request.Lines.Select(line => line.ProductId).Distinct().ToArray();
        var products = await db.Products
            .Where(product => product.BakeryId == bakeryId && productIds.Contains(product.Id))
            .ToDictionaryAsync(product => product.Id, ct);

        var missingProduct = productIds.FirstOrDefault(id => !products.ContainsKey(id));
        if (missingProduct != Guid.Empty)
            throw new ArgumentException("Uma ou mais linhas referem-se a produtos que não pertencem a esta padaria.");

        var costs = new Dictionary<Guid, decimal>();
        foreach (var productId in productIds)
        {
            var product = products[productId];
            if (!product.CostPrice.HasValue)
                throw new ArgumentException($"Defina o custo de produção de \"{product.Name}\" antes de importar as vendas.");
            costs[productId] = product.CostPrice.Value;
        }

        var totalRevenue = request.Lines.Sum(line => line.Amount);
        var totalCost = request.Lines.Sum(line => decimal.Round(costs[line.ProductId] * line.Quantity, 2));
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Serialize imports sharing the same tenant and import key. This makes
        // the duplicate check reliable under concurrent retries in PostgreSQL.
        if (db.Database.IsNpgsql())
        {
            var lockKey = $"{bakeryId:N}:{request.ImportId}";
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", ct);
        }
        if (await db.FinancialTransactions.AnyAsync(
                item => item.BakeryId == bakeryId && item.Reference == importReference, ct))
            throw new PosImportAlreadyExistsException();

        foreach (var line in request.Lines)
        {
            var product = products[line.ProductId];
            var description = $"{line.Quantity} x {product.Name} (importação POS)";
            db.FinancialTransactions.Add(new FinancialTransaction
            {
                BakeryId = bakeryId,
                Type = "income",
                Category = "sales",
                Amount = line.Amount,
                Description = description,
                TransactionDate = line.TransactionDate,
                PaymentMethod = line.PaymentMethod,
                Reference = importReference
            });
            db.FinancialTransactions.Add(new FinancialTransaction
            {
                BakeryId = bakeryId,
                Type = "expense",
                Category = "cost_of_goods",
                Amount = decimal.Round(costs[line.ProductId] * line.Quantity, 2),
                Description = $"Custo de {description}",
                TransactionDate = line.TransactionDate,
                PaymentMethod = line.PaymentMethod,
                Reference = importReference
            });
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new PosSaleImportResult(
            request.Lines.Count,
            totalRevenue,
            totalCost,
            totalRevenue - totalCost
        );
    }
}

public sealed class PosImportAlreadyExistsException : Exception { }
