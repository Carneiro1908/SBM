using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;

namespace SBM.BprApi.Endpoints;

public static class AiSetupEndpoints
{
    private const int MaxFileBytes = 15 * 1024 * 1024;

    public static void MapAiSetupEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/bpr/{businessId:guid}/ai-setup")
            .WithTags("AI Setup").RequireAuthorization();

        group.MapGet("/usage", async (HttpContext context, [Microsoft.AspNetCore.Mvc.FromServices] BakeryDbContext db, CancellationToken ct) =>
        {
            if (!TryUserId(context, out var userId)) return Results.Unauthorized();
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var used = await db.Database.SqlQuery<int>($"""
                SELECT COUNT(*)::int AS "Value" FROM ai_setup_daily_usage
                WHERE user_id = {userId} AND usage_date = {today}
                """).SingleAsync(ct) > 0;
            return Results.Ok(new { usedToday = used, available = !used, date = today });
        }).WithSummary("Check whether the daily Gemini setup analysis is available.");

        group.MapPost("/analyze", async Task<IResult> (
            Guid businessId, HttpContext context, [Microsoft.AspNetCore.Mvc.FromServices] BakeryDbContext db, IHttpClientFactory clients,
            IConfiguration configuration, CancellationToken ct) =>
        {
            if (!TryUserId(context, out var userId)) return Results.Unauthorized();
            if (!context.Request.HasFormContentType) return Results.BadRequest(new { error = "Envie um ficheiro em formato multipart/form-data." });
            if (context.Request.ContentLength is > MaxFileBytes + 64 * 1024)
                return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            var form = await context.Request.ReadFormAsync(ct);
            var file = form.Files.GetFile("file");
            if (file is null || file.Length == 0) return Results.BadRequest(new { error = "Selecione um documento ou imagem." });
            if (file.Length > MaxFileBytes) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var claimed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO ai_setup_daily_usage (user_id, usage_date)
                VALUES ({userId}, {today}) ON CONFLICT (user_id, usage_date) DO NOTHING
                """, ct);
            if (claimed == 0)
                return Results.Conflict(new { error = "Já utilizou a análise com IA de hoje. Pode voltar a usar amanhã.", usedToday = true });

            using var content = new MultipartFormDataContent();
            await using var stream = file.OpenReadStream();
            var fileContent = new StreamContent(stream);
            fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(
                string.IsNullOrWhiteSpace(file.ContentType) ? "application/octet-stream" : file.ContentType);
            content.Add(fileContent, "file", Path.GetFileName(file.FileName));
            var readerUrl = configuration["AiSetup:ReaderUrl"] ?? "http://cash-close-reader:8080";
            try
            {
                using var response = await clients.CreateClient("ai-reader").PostAsync(
                    $"{readerUrl.TrimEnd('/')}/v1/business-setup/parse", content, ct);
                var body = await response.Content.ReadAsStringAsync(ct);
                return Results.Content(body, response.Content.Headers.ContentType?.ToString() ?? "application/json", statusCode: (int)response.StatusCode);
            }
            catch (HttpRequestException)
            {
                return Results.Problem("O serviço de análise está temporariamente indisponível. A utilização de hoje foi contabilizada.", statusCode: 503);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                return Results.Problem("O serviço de análise demorou demasiado tempo a responder. A utilização de hoje foi contabilizada.", statusCode: 504);
            }
        }).WithSummary("Analyze a setup document with Gemini; limited to one attempt per user per UTC day.");
    }

    private static bool TryUserId(HttpContext context, out Guid userId)
        => Guid.TryParse(context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out userId);
}
