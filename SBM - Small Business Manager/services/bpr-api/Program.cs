// =============================================================================
// BPR API - Program.cs
// =============================================================================

using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SBM.BprApi.Data;
using SBM.BprApi.Endpoints;
using SBM.BprApi.Middleware;
using SBM.BprApi.Services;
using SBM.BprApi.Settings;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Configuration
// ---------------------------------------------------------------------------
var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>()
    ?? throw new InvalidOperationException("JWT settings are missing.");
if (Encoding.UTF8.GetByteCount(jwtSettings.SecretKey) < 64 ||
    jwtSettings.SecretKey.Contains("CHANGE", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("JWT secret must be configured with at least 64 bytes of unique entropy.");
if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("BakeryDb")))
    throw new InvalidOperationException("The BakeryDb PostgreSQL connection string is required.");
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(
        builder.Configuration["DataProtection:KeysPath"] ??
        Path.Combine(AppContext.BaseDirectory, "keys")))
    .SetApplicationName(builder.Configuration["DataProtection:ApplicationName"] ?? "SBM.BprApi");

// ---------------------------------------------------------------------------
// Database (dedicated bakery PostgreSQL database)
// ---------------------------------------------------------------------------
builder.Services.AddDbContext<BakeryDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("BakeryDb"))
           .UseSnakeCaseNamingConvention());

// ---------------------------------------------------------------------------
// Authentication (validates JWTs issued by the Auth API)
// ---------------------------------------------------------------------------
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer           = true,
            ValidateAudience         = true,
            ValidateLifetime         = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer              = jwtSettings.Issuer,
            ValidAudience            = jwtSettings.Audience,
            IssuerSigningKey         = new SymmetricSecurityKey(
                                           Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),
            ClockSkew                = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("admin", policy => policy.RequireClaim("platform_admin", "true"));
});
builder.Services.AddRateLimiter(options =>
{
    options.AddPolicy("ai_parse_limiter", context =>
    {
        var partition = context.User.FindFirst("sub")?.Value
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(partition, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 30,
            Window = TimeSpan.FromHours(1),
            QueueLimit = 0,
            AutoReplenishment = true
        });
    });
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
// Some legacy API contracts still return EF entities with populated inverse
// navigations. IgnoreCycles prevents those object graphs from turning a
// successful database query into a JSON serialization HTTP 500.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);

// ---------------------------------------------------------------------------
// CORS
// ---------------------------------------------------------------------------
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        policy.WithOrigins(builder.Configuration.GetSection("AllowedOrigins").Get<string[]>()
                           ?? ["http://localhost:3000"])
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

// ---------------------------------------------------------------------------
// Application Services
// ---------------------------------------------------------------------------
builder.Services.AddHttpClient();
builder.Services.AddHttpClient("ai-reader", client =>
    client.Timeout = TimeSpan.FromSeconds(45));
builder.Services.AddScoped<IBakeryService, BakeryService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IRecipeService, RecipeService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IAppointmentService, AppointmentService>();
builder.Services.AddScoped<INtfyNotificationService, NtfyNotificationService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<ICustomOrderService, CustomOrderService>();
builder.Services.AddScoped<IPurchasingService, PurchasingService>();
builder.Services.AddScoped<IInventoryService, InventoryService>();
builder.Services.AddScoped<IProductionPlanService, ProductionPlanService>();
builder.Services.AddScoped<IFinancialService, FinancialService>();
builder.Services.AddScoped<IServiceService, ServiceService>();
builder.Services.AddScoped<IWasteService, WasteService>();
builder.Services.AddScoped<IPredictiveService, PredictiveService>();
builder.Services.AddHostedService<NtfyNotificationWorker>();
builder.Services.AddHostedService<ScheduledBusinessDeletionService>();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

// ---------------------------------------------------------------------------
// Swagger
// ---------------------------------------------------------------------------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title       = "SBM BPR API",
        Version     = "v1",
        Description = "Bakery management API for the Small Business Manager platform."
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name         = "Authorization",
        Type         = SecuritySchemeType.Http,
        Scheme       = "bearer",
        BearerFormat = "JWT",
        In           = ParameterLocation.Header
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

// ---------------------------------------------------------------------------
// Build and Configure Pipeline
// ---------------------------------------------------------------------------
var app = builder.Build();
app.UseExceptionHandler();

await BakeryDatabaseInitializer.InitializeAsync(app.Services, builder.Configuration, app.Environment);
using (var startupScope = app.Services.CreateScope())
{
    var database = startupScope.ServiceProvider.GetRequiredService<BakeryDbContext>();
    if (!await BakeryDatabaseReadiness.IsReadyAsync(database, CancellationToken.None))
        throw new InvalidOperationException(
            "Bakery database schema does not match the API model. Apply the documented schema repair before serving requests.");
}
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "SBM BPR API v1"));
}

app.UseForwardedHeaders();
app.UseHttpsRedirection();
app.UseCors("FrontendPolicy");
app.UseAuthentication();
app.UseAuthorization();
// The AI limiter partitions by the authenticated subject when available.
// It must run after authentication so requests are not all charged to a proxy IP.
app.UseRateLimiter();
app.UseMiddleware<BakeryTenantMiddleware>();
app.MapGet("/health", async (BakeryDbContext db, CancellationToken ct) =>
    await BakeryDatabaseReadiness.IsReadyAsync(db, ct)
        ? Results.Ok(new { status = "healthy", service = "bpr-api" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable))
    .AllowAnonymous();
app.MapGet("/health/live", () => Results.Ok(new { status = "live", service = "bpr-api" }))
    .AllowAnonymous();
app.MapGet("/health/ready", async (BakeryDbContext db, CancellationToken ct) =>
    await BakeryDatabaseReadiness.IsReadyAsync(db, ct)
        ? Results.Ok(new { status = "ready", service = "bpr-api" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable))
    .AllowAnonymous();

// Register all bakery endpoint groups
app.MapBakeryEndpoints();
app.MapProductEndpoints();
app.MapRecipeEndpoints();
app.MapCustomerEndpoints();
app.MapServiceEndpoints();
app.MapStaffEndpoints();
app.MapAppointmentEndpoints();
app.MapOrderEndpoints();
app.MapCustomOrderEndpoints();
app.MapPurchasingEndpoints();
app.MapInventoryEndpoints();
app.MapProductionPlanEndpoints();
app.MapFinancialEndpoints();
app.MapCashCloseEndpoints();
app.MapAiSetupEndpoints();
app.MapWasteEndpoints();
app.MapPredictiveEndpoints();
app.MapNtfyEndpoints();
app.MapNtfyAlertEndpoints();

app.Run();
