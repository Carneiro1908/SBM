using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Middleware;
using SBM.BprApi.Models;
using SBM.BprApi.Services;
using SBM.BprApi.Settings;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Xunit;

namespace SBM.ServiceTests;

public sealed class BakeryServiceTests
{
    [Fact]
    public async Task OrderTotalsUseCatalogPricesAndInventoryMovementsAdjustStock()
    {
        await using var database = await BakeryTestDatabase.CreateAsync();
        var bakery = NewBakery("orders", Guid.NewGuid());
        var customer = new Customer { BakeryId = bakery.Id, FullName = "Customer" };
        var product = new Product { BakeryId = bakery.Id, Name = "Bread", Price = 3.25m };
        database.Db.AddRange(bakery, customer, product);
        await database.Db.SaveChangesAsync();

        var orders = new OrderService(database.Db);
        var created = await orders.CreateAsync(
            new Order
            {
                BakeryId = bakery.Id,
                CustomerId = customer.Id,
                OrderNumber = 1001,
                DiscountAmount = 1m,
                TaxAmount = 0.5m
            },
            [new OrderItem { ProductId = product.Id, Quantity = 4m, UnitPrice = 99m }]);

        Assert.Equal(13m, created.Subtotal);
        Assert.Equal(12.5m, created.TotalAmount);
        Assert.Equal(3.25m, Assert.Single(created.Items).UnitPrice);
        Assert.Equal(13m, created.Items.Single().TotalPrice);

        var inventoryItem = new InventoryItem
        {
            BakeryId = bakery.Id,
            Name = "Flour",
            Unit = "kg",
            Quantity = 3m,
            MinQuantity = 2m
        };
        database.Db.InventoryItems.Add(inventoryItem);
        await database.Db.SaveChangesAsync();

        var inventory = new InventoryService(database.Db);
        var movement = await inventory.RecordMovementAsync(new InventoryMovement
        {
            InventoryItemId = inventoryItem.Id,
            MovementType = "usage",
            Quantity = -1.5m
        });

        Assert.Equal(-1.5m, movement.Quantity);
        Assert.Equal(1.5m, (await database.Db.InventoryItems.FindAsync(inventoryItem.Id))!.Quantity);
        Assert.Contains(await inventory.GetByBakeryAsync(bakery.Id, lowStockOnly: true),
            item => item.Id == inventoryItem.Id);
        Assert.Empty(await inventory.GetByBakeryAsync(Guid.NewGuid()));
        Assert.Single(await inventory.GetMovementsAsync(inventoryItem.Id));
    }

    [Fact]
    public async Task FinancialSummaryIsBakeryScopedAndPosImportsAreAtomicAndIdempotent()
    {
        await using var database = await BakeryTestDatabase.CreateAsync();
        var bakery = NewBakery("finance", Guid.NewGuid());
        var otherBakery = NewBakery("other-finance", Guid.NewGuid());
        var product = new Product
        {
            BakeryId = bakery.Id,
            Name = "Cake",
            Price = 12m,
            CostPrice = 2.5m
        };
        database.Db.AddRange(bakery, otherBakery, product);
        await database.Db.SaveChangesAsync();

        var service = new FinancialService(database.Db);
        var date = new DateOnly(2026, 10, 2);
        var request = new PosSaleImportRequest(
            "test-import-00001",
            [new PosSaleImportLine(product.Id, 3m, 36m, date, "cash")]);
        var result = await service.ImportPosSalesAsync(bakery.Id, request);

        Assert.Equal(1, result.LinesImported);
        Assert.Equal(36m, result.TotalRevenue);
        Assert.Equal(7.5m, result.TotalCost);
        Assert.Equal(28.5m, result.GrossProfit);
        await Assert.ThrowsAsync<PosImportAlreadyExistsException>(
            () => service.ImportPosSalesAsync(bakery.Id, request));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ImportPosSalesAsync(
            bakery.Id,
            new PosSaleImportRequest(
                "another-import-0001",
                [new PosSaleImportLine(Guid.NewGuid(), 1m, 10m, date, null)])));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ImportPosSalesAsync(
            bakery.Id,
            new PosSaleImportRequest(
                "empty-product-import-01",
                [new PosSaleImportLine(Guid.Empty, 1m, 10m, date, "cash")])));
        await Assert.ThrowsAsync<ArgumentException>(() => service.ImportPosSalesAsync(
            bakery.Id,
            new PosSaleImportRequest(
                "invalid-payment-import-1",
                [new PosSaleImportLine(product.Id, 1m, 10m, date, "crypto")])));

        var summary = await service.GetSummaryAsync(
            bakery.Id, date, date);
        Assert.Equal(36m, summary.TotalIncome);
        Assert.Equal(7.5m, summary.TotalExpenses);
        Assert.Equal(28.5m, summary.NetProfit);
        Assert.Equal(2, summary.TransactionCount);
        Assert.Empty(await service.GetByBakeryAsync(otherBakery.Id, null, null));
    }

    [Fact]
    public async Task CustomerLifecycleCreatesLoyaltySearchesAndDeactivatesWithinBakery()
    {
        await using var database = await BakeryTestDatabase.CreateAsync();
        var bakery = NewBakery("customer-lifecycle", Guid.NewGuid());
        database.Db.Bakeries.Add(bakery);
        await database.Db.SaveChangesAsync();
        var service = new CustomerService(database.Db);

        var created = await service.CreateAsync(new Customer
        {
            BakeryId = bakery.Id,
            FullName = "Ana Silva",
            Email = "ana@example.test",
            Phone = "+351910000001"
        });

        Assert.NotNull(created.LoyaltyAccount);
        Assert.Equal(bakery.Id, created.LoyaltyAccount.BakeryId);
        Assert.Single(await service.GetByBakeryAsync(bakery.Id, "ANA"));
        Assert.Empty(await service.GetByBakeryAsync(Guid.NewGuid(), null));

        var updated = await service.UpdateAsync(created.Id, new Customer
        {
            FullName = "Ana Santos",
            Phone = "+351910000002"
        });
        Assert.Equal("Ana Santos", updated!.FullName);
        Assert.Equal("+351910000002", updated.Phone);
        Assert.True(await service.DeactivateAsync(created.Id));
        Assert.Empty(await service.GetByBakeryAsync(bakery.Id, null));
        Assert.False(await service.DeactivateAsync(Guid.NewGuid()));
    }

    [Fact]
    public async Task TenantScopedProductAndCustomerOperationsCannotCrossBakeryBoundaries()
    {
        await using var database = await BakeryTestDatabase.CreateAsync();
        var firstBakery = NewBakery("tenant-first", Guid.NewGuid());
        var secondBakery = NewBakery("tenant-second", Guid.NewGuid());
        var foreignProduct = new Product
        {
            BakeryId = secondBakery.Id,
            Name = "Private product",
            Price = 4.25m
        };
        var foreignCustomer = new Customer
        {
            BakeryId = secondBakery.Id,
            FullName = "Private customer",
            Email = "private@example.test"
        };
        database.Db.AddRange(firstBakery, secondBakery, foreignProduct, foreignCustomer);
        await database.Db.SaveChangesAsync();

        var products = new ProductService(database.Db);
        Assert.Empty(await products.GetByBakeryAsync(firstBakery.Id));
        Assert.Null(await products.GetByIdAsync(firstBakery.Id, foreignProduct.Id));
        Assert.Null(await products.UpdateAsync(firstBakery.Id, foreignProduct.Id, new Product
        {
            Name = "Tampered product",
            Price = 1m
        }));
        Assert.False(await products.DeleteAsync(firstBakery.Id, foreignProduct.Id));

        var customers = new CustomerService(database.Db);
        Assert.Empty(await customers.GetByBakeryAsync(firstBakery.Id, search: null));
        Assert.Null(await customers.GetByIdAsync(firstBakery.Id, foreignCustomer.Id));
        Assert.Null(await customers.UpdateAsync(firstBakery.Id, foreignCustomer.Id, new Customer
        {
            FullName = "Tampered customer"
        }));
        Assert.False(await customers.DeactivateAsync(firstBakery.Id, foreignCustomer.Id));

        Assert.Equal("Private product", (await database.Db.Products.SingleAsync()).Name);
        Assert.True((await database.Db.Products.SingleAsync()).IsAvailable);
        Assert.Equal("Private customer", (await database.Db.Customers.SingleAsync()).FullName);
        Assert.True((await database.Db.Customers.SingleAsync()).IsActive);
    }

    [Fact]
    public async Task ProductLifecycleFiltersAvailability()
    {
        await using var database = await BakeryTestDatabase.CreateAsync();
        var bakery = NewBakery("catalog-lifecycle", Guid.NewGuid());
        var available = new Product { BakeryId = bakery.Id, Name = "Available loaf", Price = 4m };
        var unavailable = new Product
        {
            BakeryId = bakery.Id,
            Name = "Unavailable loaf",
            Price = 5m,
            IsAvailable = false
        };
        database.Db.AddRange(bakery, available, unavailable);
        await database.Db.SaveChangesAsync();

        var products = new ProductService(database.Db);
        Assert.Single(await products.GetByBakeryAsync(bakery.Id, availableOnly: true));
        Assert.Equal(2, (await products.GetByBakeryAsync(bakery.Id)).Count());
        Assert.True(await products.DeleteAsync(available.Id));
        Assert.Empty(await products.GetByBakeryAsync(bakery.Id, availableOnly: true));
        Assert.False(await products.DeleteAsync(Guid.NewGuid()));


    }

    [Fact]
    public async Task WasteReportCalculatesLossAndKeepsRecordsTenantScoped()
    {
        await using var database = await BakeryTestDatabase.CreateAsync();
        var bakery = NewBakery("waste", Guid.NewGuid());
        var otherBakery = NewBakery("other-waste", Guid.NewGuid());
        var product = new Product
        {
            BakeryId = bakery.Id,
            Name = "Short shelf-life bread",
            Price = 5m,
            CostPrice = 2m,
            ShelfLifeDays = 2
        };
        database.Db.AddRange(bakery, otherBakery, product);
        await database.Db.SaveChangesAsync();
        var recordedDate = new DateOnly(2026, 10, 3);
        var service = new WasteService(database.Db);

        var waste = await service.RecordWasteAsync(new WasteRecord
        {
            BakeryId = bakery.Id,
            ProductId = product.Id,
            Quantity = 3m,
            RecordedDate = recordedDate
        });
        Assert.Equal(6m, waste.EstimatedLossAmount);

        var report = await service.GetWasteReportAsync(
            bakery.Id, recordedDate, recordedDate.AddDays(1));
        Assert.Equal(6m, report.TotalLossAmount);
        Assert.Equal(1, report.WasteRecordCount);
        Assert.Single(report.Records);
        Assert.Empty((await service.GetWasteReportAsync(
            otherBakery.Id, null, null)).Records);

    }

    [Fact]
    public async Task InvalidLegacyServiceDurationDoesNotGenerateAppointmentSlots()
    {
        await using var database = await BakeryTestDatabase.CreateAsync();
        var bakery = NewBakery("invalid-service-duration", Guid.NewGuid());
        var service = new SBM.BprApi.Models.Service
        {
            BakeryId = bakery.Id,
            Name = "Invalid legacy service",
            DurationMinutes = 0
        };
        database.Db.AddRange(bakery, service, new BakerySettings { BakeryId = bakery.Id });
        await database.Db.SaveChangesAsync();

        var appointments = new AppointmentService(database.Db, NullService.Create<INtfyNotificationService>());
        await Assert.ThrowsAsync<DomainConflictException>(() => appointments.GetAvailableSlotsAsync(
            bakery.Id, service.Id, DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1))));
    }

    [Fact]
    public async Task AppointmentSlotsAccountForBookingsThatStartedOnThePreviousDay()
    {
        await using var database = await BakeryTestDatabase.CreateAsync();
        var bakery = NewBakery("overnight-appointment", Guid.NewGuid());
        var customer = new Customer { BakeryId = bakery.Id, FullName = "Overnight Customer" };
        var service = new SBM.BprApi.Models.Service
        {
            BakeryId = bakery.Id,
            Name = "Long consultation",
            DurationMinutes = 60
        };
        var date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
        var dayStart = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        database.Db.AddRange(
            bakery,
            customer,
            service,
            new BakerySettings { BakeryId = bakery.Id, AppointmentSlotMinutes = 60 },
            new Appointment
            {
                BakeryId = bakery.Id,
                CustomerId = customer.Id,
                ServiceId = service.Id,
                ScheduledAt = dayStart.AddDays(-1).AddHours(10),
                EndsAt = dayStart.AddHours(8),
                Status = "confirmed"
            });
        await database.Db.SaveChangesAsync();

        var appointments = new AppointmentService(database.Db, NullService.Create<INtfyNotificationService>());
        var slots = await appointments.GetAvailableSlotsAsync(bakery.Id, service.Id, date);

        Assert.DoesNotContain(new TimeOnly(7, 0), slots);
        Assert.Contains(new TimeOnly(8, 0), slots);
    }

    [Fact]
    public async Task TenantMiddlewareAllowsOnlyTheRequestingOwnersStaffOrExplicitBusinessAccess()
    {
        await using var database = await BakeryTestDatabase.CreateAsync();
        var ownerId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var bakery = NewBakery("tenant", ownerId);
        database.Db.Bakeries.Add(bakery);
        database.Db.StaffMembers.Add(new StaffMember
        {
            BakeryId = bakery.Id,
            UserId = staffId,
            DisplayName = "Staff",
            IsActive = true
        });
        await database.Db.SaveChangesAsync();

        Assert.Equal(StatusCodes.Status200OK,
            await InvokeTenantMiddleware(database.Db, bakery.Id, ownerId));
        Assert.Equal(StatusCodes.Status200OK,
            await InvokeTenantMiddleware(
                database.Db, null, ownerId, path: $"/api/bpr/{bakery.Id}", routeId: bakery.Id));
        Assert.Equal(StatusCodes.Status200OK,
            await InvokeTenantMiddleware(database.Db, bakery.Id, staffId));
        Assert.Equal(StatusCodes.Status200OK,
            await InvokeTenantMiddleware(
                database.Db, bakery.Id, memberId,
                $"bakery:owner:{bakery.Id}"));
        Assert.Equal(StatusCodes.Status200OK,
            await InvokeTenantMiddleware(database.Db, bakery.Id, memberId,
                $"mercearia:owner:{bakery.Id}", allowedBusinessTypes: ["mercearia", "frutaria"]));
        Assert.Equal(StatusCodes.Status200OK,
            await InvokeTenantMiddleware(database.Db, bakery.Id, memberId,
                $"frutaria:owner:{bakery.Id}", allowedBusinessTypes: ["mercearia", "frutaria"]));
        Assert.Equal(StatusCodes.Status403Forbidden,
            await InvokeTenantMiddleware(database.Db, bakery.Id, memberId,
                $"mercearia:owner:{bakery.Id}"));
        Assert.Equal(StatusCodes.Status403Forbidden,
            await InvokeTenantMiddleware(database.Db, bakery.Id, Guid.NewGuid()));
        Assert.Equal(StatusCodes.Status403Forbidden,
            await InvokeTenantMiddleware(
                database.Db, null, Guid.NewGuid(), path: $"/api/bpr/{bakery.Id}", routeId: bakery.Id));
        Assert.Equal(StatusCodes.Status200OK,
            await InvokeTenantMiddleware(
                database.Db, bakery.Id, Guid.NewGuid(), platformAdmin: true));
        Assert.Equal(StatusCodes.Status200OK,
            await InvokeTenantMiddleware(database.Db, null, null, path: "/api/bpr"));
    }

    private static Bakery NewBakery(string slug, Guid ownerId)
        => new()
        {
            OwnerUserId = ownerId,
            Name = slug,
            Slug = slug,
            Timezone = "UTC"
        };

    private static async Task<int> InvokeTenantMiddleware(
        SBM.BprApi.Data.BakeryDbContext db,
        Guid? bakeryId,
        Guid? userId,
        string? businessAccess = null,
        bool platformAdmin = false,
        string path = "/api/orders",
        Guid? routeId = null,
        string[]? allowedBusinessTypes = null)
    {
        var claims = new List<Claim>();
        if (userId.HasValue)
            claims.Add(new Claim(JwtRegisteredClaimNames.Sub, userId.Value.ToString()));
        if (businessAccess is not null)
            claims.Add(new Claim("business_access", businessAccess));
        if (platformAdmin)
            claims.Add(new Claim("platform_admin", "true"));
        var context = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))
        };
        context.Request.Path = path;
        if (bakeryId.HasValue)
            context.Request.RouteValues["businessId"] = bakeryId.Value.ToString();
        if (routeId.HasValue)
            context.Request.RouteValues["id"] = routeId.Value.ToString();
        context.Response.Body = new MemoryStream();

        var configurationValues = allowedBusinessTypes?.Select((slug, index) =>
            new KeyValuePair<string, string?>($"Tenant:AllowedBusinessTypeSlugs:{index}", slug));
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configurationValues)
            .Build();
        await new BakeryTenantMiddleware(_ => Task.CompletedTask).InvokeAsync(context, db, configuration);
        return context.Response.StatusCode;
    }

}
