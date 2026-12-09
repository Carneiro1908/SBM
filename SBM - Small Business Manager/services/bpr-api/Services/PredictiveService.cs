// Services/PredictiveService.cs
// Predictive analytics combining day-of-week demand, weather conditions, and sales history.

using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Services;

public record ProductionRecommendation(
    Guid ProductId,
    string ProductName,
    string CategoryName,
    decimal RecommendedBatchQty,
    decimal HistoricalAvgSales,
    decimal WeatherMultiplier,
    string Explanation
);

public interface IPredictiveService
{
    Task<IEnumerable<ProductionRecommendation>> GetBatchRecommendationsAsync(
        Guid bakeryId, DateOnly targetDate, string weatherCondition, CancellationToken ct = default);
}

public class PredictiveService(BakeryDbContext db) : IPredictiveService
{
    public async Task<IEnumerable<ProductionRecommendation>> GetBatchRecommendationsAsync(
        Guid bakeryId, DateOnly targetDate, string weatherCondition, CancellationToken ct = default)
    {
        var dayOfWeek = targetDate.DayOfWeek;
        var products = await db.Products
            .Include(p => p.Category)
            .Where(p => p.BakeryId == bakeryId && p.IsAvailable)
            .ToListAsync(ct);

        // Fetch order items from past 30 days
        var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
        var orderItems = await db.OrderItems
            .Include(o => o.Order)
            .Where(i => i.Order.BakeryId == bakeryId && i.Order.CreatedAt >= thirtyDaysAgo)
            .ToListAsync(ct);

        // Weather multiplier calculation
        // Rainy -> +15% bread sales
        // Cold -> +20% cake/pastry sales
        // Sunny -> +15% drinks/confectionery sales
        var weather = (weatherCondition ?? "sunny").ToLower();

        var result = new List<ProductionRecommendation>();

        foreach (var prod in products)
        {
            var productOrders = orderItems
                .Where(i => i.ProductId == prod.Id && i.Order.CreatedAt.DayOfWeek == dayOfWeek)
                .ToList();

            var totalHistoricalQty = productOrders.Sum(i => i.Quantity);
            var countOfDays = Math.Max(1, productOrders.Select(i => i.Order.CreatedAt.Date).Distinct().Count());
            var baseAvg = totalHistoricalQty / countOfDays;
            string categoryName = prod.Category?.Name ?? "Geral";

            var normalizedCategory = categoryName.Normalize(System.Text.NormalizationForm.FormD);
            normalizedCategory = string.Concat(normalizedCategory.Where(character =>
                System.Globalization.CharUnicodeInfo.GetUnicodeCategory(character) !=
                System.Globalization.UnicodeCategory.NonSpacingMark)).ToLowerInvariant();
            var isBread = normalizedCategory.Contains("pao") || normalizedCategory.Contains("bread");
            var isConfectionery = normalizedCategory.Contains("bolo") ||
                normalizedCategory.Contains("pastel") ||
                normalizedCategory.Contains("sobremesa") ||
                normalizedCategory.Contains("doce");
            if (baseAvg == 0) baseAvg = isBread ? 35 : 15;
            decimal weatherMultiplier = 1.0m;

            if (weather == "rainy" && isBread) weatherMultiplier = 1.15m;
            else if (weather == "cold" && isConfectionery) weatherMultiplier = 1.20m;
            else if (weather == "sunny" && (normalizedCategory.Contains("bebida") || isConfectionery))
                weatherMultiplier = 1.15m;

            var recommendedQty = Math.Round(baseAvg * weatherMultiplier);

            string explanation = $"Média hist. para {dayOfWeek}: {baseAvg:F1} un. " +
                                 $"(Ajuste de clima '{weather}': {(weatherMultiplier - 1.0m) * 100:+#;-#;+0}%)";

            result.Add(new ProductionRecommendation(
                ProductId: prod.Id,
                ProductName: prod.Name,
                CategoryName: categoryName,
                RecommendedBatchQty: recommendedQty,
                HistoricalAvgSales: Math.Round(baseAvg, 1),
                WeatherMultiplier: weatherMultiplier,
                Explanation: explanation
            ));
        }

        return result;
    }
}
