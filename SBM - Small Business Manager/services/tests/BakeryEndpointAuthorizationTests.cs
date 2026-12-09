using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SBM.BprApi.Endpoints;
using SBM.BprApi.Services;
using Xunit;

namespace SBM.ServiceTests;

public sealed class BakeryEndpointAuthorizationTests
{
    [Fact]
    public async Task EveryProtectedBakeryRouteRejectsAnonymousRequests()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication("test")
            .AddScheme<AuthenticationSchemeOptions, AnonymousTestHandler>("test", _ => { });
        builder.Services.AddAuthorization(options =>
            options.AddPolicy("admin", policy => policy.RequireClaim("platform_admin", "true")));
        builder.Services.AddScoped(_ => NullService.Create<IBakeryService>());
        builder.Services.AddScoped(_ => NullService.Create<IProductService>());
        builder.Services.AddScoped(_ => NullService.Create<ICustomerService>());
        builder.Services.AddScoped(_ => NullService.Create<IServiceService>());
        builder.Services.AddScoped(_ => NullService.Create<IAppointmentService>());
        builder.Services.AddScoped(_ => NullService.Create<IOrderService>());
        builder.Services.AddScoped(_ => NullService.Create<IInventoryService>());
        builder.Services.AddScoped(_ => NullService.Create<IProductionPlanService>());
        builder.Services.AddScoped(_ => NullService.Create<IFinancialService>());
        builder.Services.AddScoped(_ => NullService.Create<IWasteService>());
        builder.Services.AddScoped(_ => NullService.Create<IPredictiveService>());

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapBakeryEndpoints();
        app.MapProductEndpoints();
        app.MapCustomerEndpoints();
        app.MapServiceEndpoints();
        app.MapAppointmentEndpoints();
        app.MapOrderEndpoints();
        app.MapInventoryEndpoints();
        app.MapProductionPlanEndpoints();
        app.MapFinancialEndpoints();
        app.MapWasteEndpoints();
        app.MapPredictiveEndpoints();
        await app.StartAsync();

        var protectedRoutes = app.Services.GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint =>
                endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0 &&
                endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .ToArray();

        Assert.NotEmpty(protectedRoutes);
        var client = app.GetTestClient();

        foreach (var endpoint in protectedRoutes)
        {
            var path = CreatePath(endpoint.RoutePattern);
            var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods
                ?? ["GET"];
            foreach (var method in methods)
            {
                using var request = new HttpRequestMessage(new HttpMethod(method), path);
                using var response = await client.SendAsync(request);
                Assert.True(response.StatusCode == HttpStatusCode.Unauthorized,
                    $"{method} {path} returned {(int)response.StatusCode}, expected 401.");
            }
        }
    }

    [Fact]
    public async Task AccountTierAdminRoutesRejectAnonymousRequests()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication("test")
            .AddScheme<AuthenticationSchemeOptions, AnonymousTestHandler>("test", _ => { });
        builder.Services.AddAuthorization(options =>
            options.AddPolicy("admin", policy => policy.RequireClaim("platform_admin", "true")));

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapAccountTierAdminEndpoints();
        await app.StartAsync();

        var routes = app.Services.GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint =>
                endpoint.RoutePattern.RawText?.StartsWith(
                    "/api/admin/account-tiers", StringComparison.Ordinal) == true)
            .ToArray();
        Assert.Equal(7, routes.Length);

        var client = app.GetTestClient();
        foreach (var endpoint in routes)
        {
            var path = CreatePath(endpoint.RoutePattern);
            var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods
                ?? ["GET"];
            foreach (var method in methods)
            {
                using var request = new HttpRequestMessage(new HttpMethod(method), path);
                using var response = await client.SendAsync(request);
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }
        }
    }

    [Fact]
    public async Task EveryAdministrativeBakeryRouteRejectsAuthenticatedNonAdministrators()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication("test")
            .AddScheme<AuthenticationSchemeOptions, AuthenticatedNonAdminTestHandler>("test", _ => { });
        builder.Services.AddAuthorization(options =>
            options.AddPolicy("admin", policy => policy.RequireClaim("platform_admin", "true")));

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapBakeryEndpoints();
        app.MapAccountTierAdminEndpoints();
        await app.StartAsync();

        var prefixes = new[]
        {
            "/api/admin/bpr",
            "/api/admin/account-tiers"
        };
        var routes = app.Services.GetRequiredService<EndpointDataSource>()
            .Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => prefixes.Any(prefix =>
                endpoint.RoutePattern.RawText?.StartsWith(prefix, StringComparison.Ordinal) == true))
            .ToArray();

        Assert.Equal(16, routes.Length);
        var client = app.GetTestClient();
        foreach (var endpoint in routes)
        {
            var path = CreatePath(endpoint.RoutePattern);
            var methods = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods
                ?? ["GET"];
            foreach (var method in methods)
            {
                using var request = new HttpRequestMessage(new HttpMethod(method), path);
                using var response = await client.SendAsync(request);
                Assert.True(response.StatusCode == HttpStatusCode.Forbidden,
                    $"{method} {path} returned {(int)response.StatusCode}, expected 403 for a non-admin.");
            }
        }
    }

    [Fact]
    public async Task AccountTierEndpointReturnsValidationProblemForUnsupportedTier()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication("test")
            .AddScheme<AuthenticationSchemeOptions, PlatformAdminTestHandler>("test", _ => { });
        builder.Services.AddAuthorization(options =>
            options.AddPolicy("admin", policy => policy.RequireClaim("platform_admin", "true")));
        builder.Services.AddSingleton(CreateUnsupportedTierService());

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapAccountTierAdminEndpoints();
        await app.StartAsync();

        using var request = new HttpRequestMessage(
            HttpMethod.Put,
            $"/api/admin/account-tiers/{Guid.NewGuid()}")
        {
            Content = System.Net.Http.Json.JsonContent.Create(new SBM.BprApi.Models.SetAccountTierRequest("premium"))
        };
        request.Headers.Add("X-Test-Admin", "true");
        using var response = await app.GetTestClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("tier", body, StringComparison.OrdinalIgnoreCase);
    }

    private static string CreatePath(RoutePattern pattern)
    {
        var path = pattern.RawText ?? "/";
        foreach (var parameter in pattern.Parameters)
        {
            var value = parameter.ParameterPolicies.Any(policy =>
                    policy.Content?.StartsWith("guid", StringComparison.OrdinalIgnoreCase) == true)
                ? Guid.Empty.ToString()
                : parameter.ParameterPolicies.Any(policy =>
                    policy.Content?.StartsWith("int", StringComparison.OrdinalIgnoreCase) == true)
                    ? "1"
                    : parameter.Default?.ToString() ?? "test";
            path = Regex.Replace(
                path,
                $@"\{{{Regex.Escape(parameter.Name)}(?:[^{{}}]*)\}}",
                value);
        }
        return path;
    }

    private static IAccountTierService CreateUnsupportedTierService()
        => DispatchProxy.Create<IAccountTierService, UnsupportedTierServiceProxy>();

    private class UnsupportedTierServiceProxy : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
            => targetMethod?.Name == nameof(IAccountTierService.IsTierSupportedAsync)
                ? Task.FromResult(false)
                : throw new NotSupportedException($"Unexpected service call: {targetMethod?.Name}");
    }

    private sealed class AnonymousTestHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
            => Task.FromResult(AuthenticateResult.NoResult());
    }

    private sealed class AuthenticatedNonAdminTestHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identity = new ClaimsIdentity(
                [new Claim("sub", Guid.NewGuid().ToString())], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class PlatformAdminTestHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var claims = new List<Claim> { new("sub", Guid.NewGuid().ToString()) };
            if (Request.Headers.ContainsKey("X-Test-Admin"))
                claims.Add(new Claim("platform_admin", "true"));
            var identity = new ClaimsIdentity(claims, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
