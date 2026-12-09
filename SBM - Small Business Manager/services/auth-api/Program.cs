// =============================================================================
// Auth API - Program.cs (Application Entry Point)
// =============================================================================
// Configures the ASP.NET Core pipeline, registers all services,
// middleware, and starts the web server.

using System.Text;
using System.Threading.RateLimiting;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using SBM.AuthApi.Data;
using SBM.AuthApi.Endpoints;
using SBM.AuthApi.Middleware;
using SBM.AuthApi.Services;
using SBM.AuthApi.Settings;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Configuration
// ---------------------------------------------------------------------------
var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>()
    ?? throw new InvalidOperationException("JWT settings are missing from configuration.");
if (Encoding.UTF8.GetByteCount(jwtSettings.SecretKey) < 64 ||
    jwtSettings.SecretKey.Contains("CHANGE", StringComparison.OrdinalIgnoreCase))
    throw new InvalidOperationException("JWT secret must be configured with at least 64 bytes of unique entropy.");
if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("AuthDb")))
    throw new InvalidOperationException("The AuthDb PostgreSQL connection string is required.");
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Requests pass through Caddy and the frontend Nginx proxy. Consume both
    // trusted forwarding hops so rate limiting sees the original client IP.
    options.ForwardLimit = 2;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// ---------------------------------------------------------------------------
// Database
// ---------------------------------------------------------------------------
builder.Services.AddDbContext<AuthDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("AuthDb"))
           .UseSnakeCaseNamingConvention());
builder.Services.AddHostedService<ScheduledAccountDeletionService>();

// ---------------------------------------------------------------------------
// Authentication and Authorization (JWT Bearer)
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
            ClockSkew                = TimeSpan.Zero  // No tolerance on token expiry
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("admin", policy => policy.RequireClaim("platform_admin", "true"));
});
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(
        builder.Configuration["DataProtection:KeysPath"] ?? Path.Combine(AppContext.BaseDirectory, "keys")))
    .SetApplicationName("SBM.AuthApi");

// ---------------------------------------------------------------------------
// Rate Limiting (protects login endpoint from brute-force attacks)
// ---------------------------------------------------------------------------
builder.Services.AddRateLimiter(options =>
{
    // Rate limit each client independently so one caller cannot lock out all accounts.
    options.AddPolicy("auth_limiter", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0,
                AutoReplenishment = true
            }));

    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
});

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
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<AccountBootstrapper>();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();

// ---------------------------------------------------------------------------
// Swagger / OpenAPI
// ---------------------------------------------------------------------------
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title       = "SBM Auth API",
        Version     = "v1",
        Description = "Authentication and user management service for the Small Business Manager platform."
    });

    // Add JWT auth header to Swagger UI
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name         = "Authorization",
        Type         = SecuritySchemeType.Http,
        Scheme       = "bearer",
        BearerFormat = "JWT",
        In           = ParameterLocation.Header,
        Description  = "Enter your JWT token."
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

// Apply pending database migrations on startup
await AuthDatabaseInitializer.InitializeAsync(app.Services);
using (var startupScope = app.Services.CreateScope())
{
    var database = startupScope.ServiceProvider.GetRequiredService<AuthDbContext>();
    if (!await AuthDatabaseReadiness.IsReadyAsync(database, CancellationToken.None))
        throw new InvalidOperationException(
            "Auth database schema does not match the API model. Apply the documented schema repair before serving requests.");
}
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "SBM Auth API v1"));
}

app.UseForwardedHeaders();
app.UseHttpsRedirection();
app.UseCors("FrontendPolicy");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// Register all endpoint groups (minimal API style)
app.MapAuthEndpoints();
app.MapUserEndpoints();
app.MapGet("/health", async (AuthDbContext db, CancellationToken ct) =>
    await AuthDatabaseReadiness.IsReadyAsync(db, ct)
        ? Results.Ok(new { status = "healthy", service = "auth-api" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable))
    .AllowAnonymous();
app.MapGet("/health/live", () => Results.Ok(new { status = "live", service = "auth-api" }))
    .AllowAnonymous();
app.MapGet("/health/ready", async (AuthDbContext db, CancellationToken ct) =>
    await AuthDatabaseReadiness.IsReadyAsync(db, ct)
        ? Results.Ok(new { status = "ready", service = "auth-api" })
        : Results.StatusCode(StatusCodes.Status503ServiceUnavailable))
    .AllowAnonymous();

app.Run();
