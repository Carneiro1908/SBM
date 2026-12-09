using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var secret = builder.Configuration["Jwt:SecretKey"] ?? throw new InvalidOperationException("JWT secret is required.");
if (Encoding.UTF8.GetByteCount(secret) < 64 || secret.Contains("CHANGE", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("JWT secret must be configured with at least 64 bytes of unique entropy.");
var jwtIssuer = builder.Configuration["Jwt:Issuer"];
var jwtAudience = builder.Configuration["Jwt:Audience"];
if (string.IsNullOrWhiteSpace(jwtIssuer) || string.IsNullOrWhiteSpace(jwtAudience))
    throw new InvalidOperationException("JWT issuer and audience are required.");
var connection = builder.Configuration.GetConnectionString("RestaurantDb") ?? throw new InvalidOperationException("RestaurantDb connection is required.");
builder.Services.AddDbContext<RestaurantDb>(options => options.UseNpgsql(connection).UseSnakeCaseNamingConvention());
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options => {
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters { ValidateIssuer=true, ValidIssuer=jwtIssuer, ValidateAudience=true, ValidAudience=jwtAudience, ValidateLifetime=true, ValidateIssuerSigningKey=true, IssuerSigningKey=new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)), ClockSkew=TimeSpan.Zero };
});
builder.Services.AddAuthorization();
builder.Services.AddHttpClient();
builder.Services.AddHttpClient("ai-reader", client =>
    client.Timeout = TimeSpan.FromSeconds(45));
builder.Services.Configure<FormOptions>(options =>
    options.MultipartBodyLengthLimit = 16 * 1024 * 1024);
builder.Services.AddRateLimiter(options => {
    options.AddPolicy("restaurant_ai_parse", context => {
        var partition = context.User.FindFirst("sub")?.Value
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions {
            PermitLimit = 10,
            Window = TimeSpan.FromHours(1),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});
var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope()) {
    var db = scope.ServiceProvider.GetRequiredService<RestaurantDb>();
    await db.Database.EnsureCreatedAsync();
    await db.Database.ExecuteSqlRawAsync("""
        CREATE TABLE IF NOT EXISTS floors (
            restaurant_id uuid PRIMARY KEY,
            layout jsonb NOT NULL DEFAULT '{{"tables": []}}'::jsonb
        );
        ALTER TABLE reservations
            ADD COLUMN IF NOT EXISTS table_ids jsonb NOT NULL DEFAULT '[]'::jsonb,
            ADD COLUMN IF NOT EXISTS duration_minutes integer NOT NULL DEFAULT 90,
            ADD COLUMN IF NOT EXISTS status varchar(20) NOT NULL DEFAULT 'confirmed',
            ADD COLUMN IF NOT EXISTS notes text;
        CREATE INDEX IF NOT EXISTS ix_reservations_restaurant_starts_status ON reservations (restaurant_id, starts_at, status);
        CREATE TABLE IF NOT EXISTS table_spends (
            id uuid PRIMARY KEY,
            restaurant_id uuid NOT NULL,
            table_id varchar(100) NOT NULL,
            description varchar(160) NOT NULL,
            amount numeric(12,2) NOT NULL,
            created_at timestamptz NOT NULL DEFAULT now()
        );
        ALTER TABLE table_spends
            ADD COLUMN IF NOT EXISTS product_id uuid,
            ADD COLUMN IF NOT EXISTS product_name varchar(160),
            ADD COLUMN IF NOT EXISTS quantity numeric(12,3),
            ADD COLUMN IF NOT EXISTS unit varchar(40),
            ADD COLUMN IF NOT EXISTS unit_price numeric(12,2);
        CREATE INDEX IF NOT EXISTS ix_table_spends_restaurant_table_created ON table_spends (restaurant_id, table_id, created_at);
        """);
}
app.UseAuthentication(); app.UseAuthorization(); app.UseRateLimiter();
app.MapGet("/health", () => Results.Ok(new { status="healthy", service="restaurant-api" })).AllowAnonymous();
var api = app.MapGroup("/api/restaurants/{restaurantId:guid}").RequireAuthorization().AddEndpointFilter(async (context, next) => {
    var id = context.HttpContext.GetRouteValue("restaurantId")?.ToString();
    var claims = context.HttpContext.User.FindAll("business_access").Select(claim => claim.Value);
    var allowed = context.HttpContext.User.HasClaim("platform_admin", "true") || context.HttpContext.User.IsInRole("PlatformAdmin") || claims.Any(value =>
        (value.StartsWith("bakery:", StringComparison.OrdinalIgnoreCase) ||
         value.StartsWith("pastry:", StringComparison.OrdinalIgnoreCase) ||
         value.StartsWith("restaurant:", StringComparison.OrdinalIgnoreCase) ||
         value.StartsWith("pequeno-restaurante:", StringComparison.OrdinalIgnoreCase)) &&
        value.EndsWith($":{id}", StringComparison.OrdinalIgnoreCase));
    return allowed ? await next(context) : Results.Forbid();
});
api.MapGet("/floor", async (Guid restaurantId, RestaurantDb db) => await db.Floors.FindAsync(restaurantId) is { } floor ? Results.Ok(NormalizeFloor(floor.Layout)) : Results.Ok(new FloorDto(null, [])));
api.MapPost("/floor/parse", async (IFormFile file, IHttpClientFactory clients, IConfiguration config, CancellationToken ct) => {
    var url = (config["AiSetup:ReaderUrl"] ?? "http://cash-close-reader:8080").TrimEnd('/') + "/v1/restaurant-floor/parse";
    if (file.Length is <= 0 or > 15 * 1024 * 1024) return Results.BadRequest(new { message = "A imagem deve ter entre 1 byte e 15 MB." });
    var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
    var mime = extension switch { ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".webp" => "image/webp", _ => null };
    if (mime is null) return Results.StatusCode(StatusCodes.Status415UnsupportedMediaType);
    using var stream = new MemoryStream(); await file.CopyToAsync(stream, ct);
    using var content = new MultipartFormDataContent();
    var image = new ByteArrayContent(stream.ToArray()); image.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(mime);
    content.Add(image, "file", Path.GetFileName(file.FileName));
    try {
        using var response = await clients.CreateClient("ai-reader").PostAsync(url, content, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        return Results.Content(body, "application/json", statusCode: (int)response.StatusCode);
    } catch (HttpRequestException) { return Results.Problem("O serviço de análise de imagens está temporariamente indisponível.", statusCode: StatusCodes.Status503ServiceUnavailable); }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Results.Problem("O serviço de análise de imagens demorou demasiado tempo a responder.", statusCode: StatusCodes.Status504GatewayTimeout); }
}).DisableAntiforgery().RequireRateLimiting("restaurant_ai_parse");
api.MapPut("/floor", async (Guid restaurantId, FloorDto dto, RestaurantDb db, ILogger<Program> logger, CancellationToken ct) => {
    if (dto.Tables.Count > 1000 || dto.Tables.Any(t => string.IsNullOrWhiteSpace(t.Id) || t.Id.Length > 100 || t.Seats is < 1 or > 100 || t.BaseSeats is < 1 or > 50 || t.X is < 0 or > 100 || t.Y is < 0 or > 100 || t.Shape is not ("round" or "square" or "rectangle")))
        return Results.ValidationProblem(new Dictionary<string,string[]> { ["floor"]=["Invalid floor plan."] });
    var tableIds = dto.Tables.Select(table => table.Id).ToArray();
    var joinedIds = dto.Tables.SelectMany(table => table.JoinedWith ?? []).ToArray();
    if (tableIds.Distinct(StringComparer.Ordinal).Count() != tableIds.Length || joinedIds.Distinct(StringComparer.Ordinal).Count() != joinedIds.Length ||
        joinedIds.Any(id => !tableIds.Contains(id, StringComparer.Ordinal)) ||
        dto.Tables.Any(table => (table.JoinedWith ?? []).Contains(table.Id, StringComparer.Ordinal) || joinedIds.Contains(table.Id, StringComparer.Ordinal) && (table.JoinedWith?.Count ?? 0) > 0))
        return Results.ValidationProblem(new Dictionary<string,string[]> { ["floor"]=["Table identifiers and group members must be unique and refer to existing tables."] });
    try {
        var entity=await db.Floors.FindAsync([restaurantId], ct); if(entity is null) db.Floors.Add(new FloorEntity { RestaurantId=restaurantId, Layout=dto }); else entity.Layout=dto;
        await db.SaveChangesAsync(ct); return Results.NoContent();
    } catch (Exception exception) {
        logger.LogError(exception, "Failed to save restaurant floor for {RestaurantId}", restaurantId);
        return Results.Problem("Não foi possível guardar a planta da sala.", statusCode: StatusCodes.Status500InternalServerError);
    }
});
api.MapGet("/reservations", async (Guid restaurantId, DateOnly? from, DateOnly? to, RestaurantDb db) => {
    var query = db.Reservations.Where(reservation => reservation.RestaurantId == restaurantId);
    if (from is not null) query = query.Where(reservation => reservation.StartsAt >= new DateTimeOffset(from.Value.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
    if (to is not null) query = query.Where(reservation => reservation.StartsAt < new DateTimeOffset(to.Value.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero));
    return Results.Ok(await query.OrderBy(reservation => reservation.StartsAt).ToListAsync());
});
api.MapPost("/reservations", async (Guid restaurantId, ReservationInput input, RestaurantDb db, CancellationToken ct) => {
    if (string.IsNullOrWhiteSpace(input.GuestName) || input.GuestName.Trim().Length > 160 || input.PartySize is < 1 or > 30 || input.StartsAt < DateTimeOffset.UtcNow.AddDays(-1) || input.DurationMinutes is < 30 or > 240)
        return Results.ValidationProblem(new Dictionary<string,string[]> { ["reservation"]=["Invalid reservation details."] });
    var layout = await db.Floors.FindAsync([restaurantId], ct);
    var selectedTables = (input.TableIds ?? []).Distinct(StringComparer.Ordinal).ToList();
    var tables = layout?.Layout.Tables ?? [];
    var joinedIds = tables.SelectMany(table => table.JoinedWith ?? []).ToHashSet(StringComparer.Ordinal);
    var selected = tables.Where(table => !joinedIds.Contains(table.Id) && selectedTables.Contains(table.Id, StringComparer.Ordinal)).ToArray();
    if (selectedTables.Count == 0 || selected.Length != selectedTables.Count)
        return Results.ValidationProblem(new Dictionary<string,string[]> { ["tableIds"]=["Select one or more valid tables."] });
    if (selected.Sum(table => table.Seats) < input.PartySize)
        return Results.ValidationProblem(new Dictionary<string,string[]> { ["tableIds"]=["The selected tables do not have enough seats for this party."] });

    await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
    var startsAt = input.StartsAt.ToUniversalTime();
    var endsAt = startsAt.AddMinutes(input.DurationMinutes);
    var overlapping = await db.Reservations.Where(reservation => reservation.RestaurantId == restaurantId && reservation.Status == "confirmed" &&
        reservation.StartsAt < endsAt && startsAt < reservation.StartsAt.AddMinutes(reservation.DurationMinutes)).ToListAsync(ct);
    if (overlapping.Any(reservation => reservation.TableIds.Intersect(selectedTables, StringComparer.Ordinal).Any()))
        return Results.Conflict(new { message = "Uma ou mais mesas já estão atribuídas a uma reserva neste horário." });

    var reservation=new Reservation { Id=Guid.NewGuid(), RestaurantId=restaurantId, GuestName=input.GuestName.Trim(), StartsAt=startsAt,
        PartySize=input.PartySize, DurationMinutes=input.DurationMinutes, TableIds=selectedTables, Status="confirmed", Notes=NormalizeNotes(input.Notes) };
    db.Reservations.Add(reservation);
    try { await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct); }
    catch (PostgresException exception) when (exception.SqlState == "40001") { return Results.Conflict(new { message = "A disponibilidade mudou durante a reserva. Atualize a sala e tente novamente." }); }
    return Results.Created($"/api/restaurants/{restaurantId}/reservations/{reservation.Id}", reservation);
});
api.MapPatch("/reservations/{reservationId:guid}/status", async (Guid restaurantId, Guid reservationId, ReservationStatusInput input, RestaurantDb db, CancellationToken ct) => {
    if (input.Status is not ("confirmed" or "cancelled" or "completed")) return Results.BadRequest(new { message="Estado de reserva inválido." });
    await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
    var reservation = await db.Reservations.SingleOrDefaultAsync(item => item.RestaurantId == restaurantId && item.Id == reservationId, ct);
    if (reservation is null) return Results.NotFound();
    if (reservation.Status == "completed" && input.Status != "completed") return Results.Conflict(new { message="Uma reserva concluída não pode ser reaberta." });
    if (input.Status == "confirmed" && reservation.Status != "confirmed") {
        var endsAt = reservation.StartsAt.AddMinutes(reservation.DurationMinutes);
        var overlapping = await db.Reservations.Where(item => item.RestaurantId == restaurantId && item.Id != reservationId && item.Status == "confirmed" &&
            item.StartsAt < endsAt && reservation.StartsAt < item.StartsAt.AddMinutes(item.DurationMinutes)).ToListAsync(ct);
        if (overlapping.Any(item => item.TableIds.Intersect(reservation.TableIds, StringComparer.Ordinal).Any()))
            return Results.Conflict(new { message="Uma ou mais mesas já estão atribuídas a uma reserva neste horário." });
    }
    reservation.Status = input.Status;
    await db.SaveChangesAsync(ct);
    await transaction.CommitAsync(ct);
    return Results.Ok(reservation);
});
api.MapGet("/table-spends", async (Guid restaurantId, RestaurantDb db, CancellationToken ct) =>
    Results.Ok(await db.TableSpends.Where(item => item.RestaurantId == restaurantId).OrderByDescending(item => item.CreatedAt).ToListAsync(ct)));
api.MapPost("/table-spends", async (Guid restaurantId, TableSpendInput input, RestaurantDb db, CancellationToken ct) => {
    if (string.IsNullOrWhiteSpace(input.TableId) || input.TableId.Length > 100 || input.ProductId == Guid.Empty ||
        string.IsNullOrWhiteSpace(input.ProductName) || input.ProductName.Trim().Length > 160 ||
        input.Quantity < 0.001m || input.Quantity > 100_000m || input.Quantity != Math.Round(input.Quantity, 3) ||
        string.IsNullOrWhiteSpace(input.Unit) || input.Unit.Trim().Length > 40 ||
        input.UnitPrice < 0 || input.UnitPrice > 1_000_000m)
        return Results.ValidationProblem(new Dictionary<string,string[]> { ["spend"]=["Selecione um produto e indique uma quantidade e preço válidos."] });
    var floor = await db.Floors.FindAsync([restaurantId], ct);
    if (floor is null || !floor.Layout.Tables.Any(table => table.Id == input.TableId)) return Results.BadRequest(new { message="A mesa selecionada já não existe na sala." });
    var amount = Math.Round(input.Quantity * input.UnitPrice, 2, MidpointRounding.AwayFromZero);
    if (amount > 1_000_000m) return Results.ValidationProblem(new Dictionary<string,string[]> { ["spend"]=["O total do consumo não pode ultrapassar 1.000.000 €."] });
    var spend = new TableSpend {
        Id=Guid.NewGuid(), RestaurantId=restaurantId, TableId=input.TableId,
        Description=input.ProductName.Trim(), ProductId=input.ProductId, ProductName=input.ProductName.Trim(),
        Quantity=input.Quantity, Unit=input.Unit.Trim(), UnitPrice=Math.Round(input.UnitPrice, 2, MidpointRounding.AwayFromZero),
        Amount=amount, CreatedAt=DateTimeOffset.UtcNow
    };
    db.TableSpends.Add(spend);
    await db.SaveChangesAsync(ct);
    return Results.Created($"/api/restaurants/{restaurantId}/table-spends/{spend.Id}", spend);
});
api.MapDelete("/table-spends/{spendId:guid}", async (Guid restaurantId, Guid spendId, RestaurantDb db, CancellationToken ct) => {
    var spend = await db.TableSpends.SingleOrDefaultAsync(item => item.RestaurantId == restaurantId && item.Id == spendId, ct);
    if (spend is null) return Results.NotFound();
    db.TableSpends.Remove(spend);
    await db.SaveChangesAsync(ct);
    return Results.NoContent();
});
app.Run();

static string? NormalizeNotes(string? notes) => string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()[..Math.Min(notes.Trim().Length, 1000)];
static FloorDto NormalizeFloor(FloorDto floor) {
    var ids = floor.Tables.Select(table => table.Id).ToHashSet(StringComparer.Ordinal);
    var tables = floor.Tables.Select(table => table with { JoinedWith = (table.JoinedWith ?? []).Where(id => id != table.Id && ids.Contains(id)).Distinct(StringComparer.Ordinal).ToList() }).ToList();
    return new FloorDto(floor.BackgroundImage, tables);
}

public sealed class RestaurantDb(DbContextOptions<RestaurantDb> options):DbContext(options) {
    public DbSet<FloorEntity> Floors=>Set<FloorEntity>(); public DbSet<Reservation> Reservations=>Set<Reservation>(); public DbSet<TableSpend> TableSpends=>Set<TableSpend>();
    protected override void OnModelCreating(ModelBuilder b) {
        b.Entity<FloorEntity>().HasKey(x=>x.RestaurantId); b.Entity<FloorEntity>().Property(x=>x.Layout).HasColumnType("jsonb");
        b.Entity<Reservation>().HasIndex(x=>new{x.RestaurantId,x.StartsAt,x.Status}); b.Entity<Reservation>().Property(x=>x.TableIds).HasColumnType("jsonb");
        b.Entity<Reservation>().Property(x=>x.Status).HasMaxLength(20);
        b.Entity<TableSpend>().HasIndex(x=>new{x.RestaurantId,x.TableId,x.CreatedAt}); b.Entity<TableSpend>().Property(x=>x.Amount).HasPrecision(12,2); b.Entity<TableSpend>().Property(x=>x.Quantity).HasPrecision(12,3); b.Entity<TableSpend>().Property(x=>x.UnitPrice).HasPrecision(12,2);
    }
}
public sealed class FloorEntity { public Guid RestaurantId {get;set;} public FloorDto Layout {get;set;}=new(null,[]); }
public sealed record FloorDto(string? BackgroundImage,List<TableDto> Tables);
public sealed record TableDto(string Id,string Name,double X,double Y,int Seats,List<string>? JoinedWith=null,int? BaseSeats=null,string Shape="round");
public sealed class Reservation { public Guid Id {get;set;} public Guid RestaurantId {get;set;} public string GuestName {get;set;}=""; public DateTimeOffset StartsAt {get;set;} public int PartySize {get;set;} public int DurationMinutes {get;set;}=90; public List<string> TableIds {get;set;}=[]; public string Status {get;set;}="confirmed"; public string? Notes {get;set;} }
public sealed record ReservationInput(string GuestName,DateTimeOffset StartsAt,int PartySize,List<string>? TableIds=null,int DurationMinutes=90,string? Notes=null);
public sealed record ReservationStatusInput(string Status);
public sealed class TableSpend { public Guid Id {get;set;} public Guid RestaurantId {get;set;} public string TableId {get;set;}=""; public string Description {get;set;}=""; public Guid? ProductId {get;set;} public string? ProductName {get;set;} public decimal? Quantity {get;set;} public string? Unit {get;set;} public decimal? UnitPrice {get;set;} public decimal Amount {get;set;} public DateTimeOffset CreatedAt {get;set;} }
public sealed record TableSpendInput(string TableId,Guid ProductId,string ProductName,decimal Quantity,string Unit,decimal UnitPrice);
