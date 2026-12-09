using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SBM.BprApi.Data;
using SBM.BprApi.Endpoints;
using SBM.BprApi.Models;
using SBM.BprApi.Services;
using Xunit;

namespace SBM.ServiceTests;

public sealed class BakeryEndpointContractTests
{
    private static readonly Guid OwnerId = Guid.Parse("00000000-0000-0000-0000-000000000015");

    [Fact]
    public async Task CustomerCreateReturnsTheFrontendDtoAndTenantRouteId()
    {
        await using var database = await BakeryTestDatabase.CreateAsync();
        var bakery = new Bakery
        {
            Id = Guid.NewGuid(),
            OwnerUserId = OwnerId,
            Name = "Contract bakery",
            Slug = "contract-bakery",
            Timezone = "UTC"
        };
        database.Db.Bakeries.Add(bakery);
        await database.Db.SaveChangesAsync();

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication("test")
            .AddScheme<AuthenticationSchemeOptions, BakeryOwnerTestHandler>("test", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<ICustomerService>(new CustomerService(database.Db));

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapCustomerEndpoints();
        await app.StartAsync();

        using var response = await app.GetTestClient().PostAsJsonAsync(
            $"/api/bpr/{bakery.Id}/customers",
            new CreateCustomerRequest("Frontend customer", "frontend@example.test", "+351912345678"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<CustomerResponse>();
        Assert.NotNull(body);
        Assert.Equal("Frontend customer", body.FullName);
        Assert.Equal(bakery.Id, body.BakeryId);
        Assert.NotNull(body.LoyaltyAccount);
        Assert.Equal("/api/bpr/" + bakery.Id + "/customers/" + body.Id,
            response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task InvalidOrderAppointmentAndProductionRequestsReturnBadRequest()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services
            .AddAuthentication("test")
            .AddScheme<AuthenticationSchemeOptions, BakeryOwnerTestHandler>("test", _ => { });
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton(NullService.Create<IOrderService>());
        builder.Services.AddSingleton(NullService.Create<IAppointmentService>());
        builder.Services.AddSingleton(NullService.Create<IProductionPlanService>());

        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapOrderEndpoints();
        app.MapAppointmentEndpoints();
        app.MapProductionPlanEndpoints();
        await app.StartAsync();

        var client = app.GetTestClient();
        var bakeryId = Guid.NewGuid();
        var resourceId = Guid.NewGuid();

        using var orderStatus = await client.PatchAsJsonAsync(
            $"/api/bpr/{bakeryId}/orders/{resourceId}/status",
            new UpdateOrderStatusRequest("unknown"));
        using var payment = await client.PatchAsJsonAsync(
            $"/api/bpr/{bakeryId}/orders/{resourceId}/payment",
            new UpdatePaymentRequest("bitcoin", "pending"));
        using var appointmentStatus = await client.PatchAsJsonAsync(
            $"/api/bpr/{bakeryId}/appointments/{resourceId}/status",
            new UpdateStatusRequest("unknown", null));
        using var production = await client.PostAsJsonAsync(
            $"/api/bpr/{bakeryId}/production-plans",
            new ProductionPlan
            {
                PlannedStartTime = new TimeOnly(8, 0),
                FermentationDurationMinutes = 0
            });

        Assert.Equal(HttpStatusCode.BadRequest, orderStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, payment.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, appointmentStatus.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, production.StatusCode);
    }

    private sealed class BakeryOwnerTestHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var identity = new ClaimsIdentity(
                [new Claim("sub", OwnerId.ToString())], Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }
}
