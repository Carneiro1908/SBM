using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;
using SBM.BprApi.Models;

namespace SBM.BprApi.Endpoints;

public sealed record CashCloseLine(string PaymentMethod, decimal Amount);
public sealed record CashCloseImport(Guid ImportId, DateOnly TransactionDate, IReadOnlyList<CashCloseLine> Lines);
public sealed record CashCloseHistoryItem(Guid Id, DateOnly TransactionDate, DateTime CreatedAt, decimal Total, IReadOnlyList<CashCloseLine> Lines);

public static class CashCloseEndpoints
{
    private const int MaxAiUploadBytes = 15 * 1024 * 1024;

    public static void MapCashCloseEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/financial/cash-closes")
            .WithTags("Cash closes").RequireAuthorization();

        group.MapGet("/", async (Guid businessId, [Microsoft.AspNetCore.Mvc.FromServices] BakeryDbContext db, CancellationToken ct) =>
        {
            var rows = await db.FinancialTransactions.Where(t => t.BakeryId == businessId &&
                    t.Reference != null && (t.Reference.StartsWith("cash-close:") || t.Reference.StartsWith("cash-close-reversal:")))
                .OrderBy(t => t.CreatedAt).ToListAsync(ct);
            var closes = rows.Where(t => t.Reference!.StartsWith("cash-close:") && !t.Reference.StartsWith("cash-close-reversal:"))
                .GroupBy(t => t.Reference!.Split(':')[1])
                .Select(grouping =>
                {
                    var items = grouping.ToList();
                    var income = items.Where(item => item.Type == "income").ToList();
                    return new CashCloseHistoryItem(Guid.ParseExact(grouping.Key, "N"),
                        income.FirstOrDefault()?.TransactionDate ?? items[0].TransactionDate,
                        items.Min(item => item.CreatedAt),
                        income.Sum(item => item.Amount),
                        income.Select(item => new CashCloseLine(item.PaymentMethod ?? "Não especificado", item.Amount)).ToArray());
                }).OrderByDescending(item => item.CreatedAt).ToArray();
            return Results.Ok(closes);
        }).WithSummary("List imported cash closes and their reversal status.");

        group.MapPost("/", async (Guid businessId, CashCloseImport request, HttpContext context, [Microsoft.AspNetCore.Mvc.FromServices] BakeryDbContext db, CancellationToken ct) =>
        {
            if (request.ImportId == Guid.Empty || request.Lines is null || request.Lines.Count is < 1 or > 50 ||
                request.Lines.Any(line => line is null || line.Amount <= 0 || line.PaymentMethod is not ("cash" or "card" or "transfer" or "mbway" or "other")))
                return Results.BadRequest(new { error = "Os dados do fecho são inválidos." });

            var key = request.ImportId.ToString("N");
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            if (db.Database.IsNpgsql())
            {
                var lockKey = $"{businessId:N}:cash-close:{key}";
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", ct);
            }
            if (await db.FinancialTransactions.AnyAsync(t => t.BakeryId == businessId &&
                    t.Reference != null && t.Reference.StartsWith($"cash-close:{key}:"), ct))
                return Results.Conflict(new { error = "Este fecho já foi registado." });

            Guid? userId = Guid.TryParse(context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var parsed) ? parsed : null;
            for (var index = 0; index < request.Lines.Count; index++)
            {
                var line = request.Lines[index];
                db.FinancialTransactions.Add(new FinancialTransaction
                {
                    BakeryId = businessId, Type = "income", Category = "sales", Amount = line.Amount,
                    Description = $"Fecho de caixa — {request.TransactionDate}", TransactionDate = request.TransactionDate,
                    PaymentMethod = line.PaymentMethod == "other" ? null : line.PaymentMethod,
                    Reference = $"cash-close:{key}:{index}", CreatedBy = userId
                });
            }
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.Created($"/api/bpr/{businessId}/financial/cash-closes/{key}", new { id = request.ImportId, total = request.Lines.Sum(line => line.Amount) });
        }).WithSummary("Import a cash close once, atomically.");

        group.MapDelete("/{id:guid}", async (Guid businessId, Guid id, [Microsoft.AspNetCore.Mvc.FromServices] BakeryDbContext db, CancellationToken ct) =>
        {
            var key = id.ToString("N");
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            if (db.Database.IsNpgsql())
            {
                var lockKey = $"{businessId:N}:cash-close:{key}";
                await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({lockKey}, 0))", ct);
            }
            var originals = await db.FinancialTransactions.Where(t => t.BakeryId == businessId &&
                t.Reference != null && (t.Reference.StartsWith($"cash-close:{key}:") ||
                    t.Reference.StartsWith($"cash-close-reversal:{key}:"))).ToListAsync(ct);
            if (originals.Count == 0) return Results.NotFound();
            db.FinancialTransactions.RemoveRange(originals);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Results.NoContent();
        }).WithSummary("Remove a cash close and its financial entries.");

        group.MapPost("/parse", async Task<IResult> (
            Guid businessId, HttpContext context, IHttpClientFactory clients,
            IConfiguration configuration, CancellationToken ct) =>
        {
            if (!context.Request.HasFormContentType)
                return Results.BadRequest(new { error = "Envie um ficheiro em formato multipart/form-data." });
            if (context.Request.ContentLength is > MaxAiUploadBytes + 64 * 1024)
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

            var form = await context.Request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file");
            if (file is null || file.Length == 0)
                return Results.BadRequest(new { error = "Selecione um documento." });
            if (file.Length > MaxAiUploadBytes)
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

            using var content = new MultipartFormDataContent();
            await using var stream = file.OpenReadStream();
            using var fileContent = new StreamContent(stream);
            if (MediaTypeHeaderValue.TryParse(file.ContentType, out var mediaType))
                fileContent.Headers.ContentType = mediaType;
            content.Add(fileContent, "file", Path.GetFileName(file.FileName));

            var readerUrl = configuration["AiSetup:ReaderUrl"] ?? "http://cash-close-reader:8080";
            try
            {
                using var response = await clients.CreateClient("ai-reader").PostAsync(
                    $"{readerUrl.TrimEnd('/')}/v1/close-reports/parse", content, ct);
                var body = await response.Content.ReadAsStringAsync(ct);
                return Results.Content(body,
                    response.Content.Headers.ContentType?.ToString() ?? "application/json",
                    statusCode: (int)response.StatusCode);
            }
            catch (HttpRequestException)
            {
                return Results.Problem("O serviço de análise está temporariamente indisponível.",
                    statusCode: StatusCodes.Status503ServiceUnavailable);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return Results.Problem("O serviço de análise demorou demasiado tempo a responder.",
                    statusCode: StatusCodes.Status504GatewayTimeout);
            }
        })
        .RequireRateLimiting("ai_parse_limiter")
        .WithSummary("Parse a cash-close report through the authenticated business API.");
    }
}
