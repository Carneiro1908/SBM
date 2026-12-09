using Microsoft.EntityFrameworkCore;
using SBM.AuthApi.Models;
using SBM.AuthApi.Services;
using Xunit;

namespace SBM.ServiceTests;

public sealed class AdminAccountListServiceTests
{
    [Fact]
    public async Task AccountListIncludesAccessDetailsAndDistinctActiveMembersPerOwnedBusiness()
    {
        await using var database = await AuthTestDatabase.CreateAsync();
        var businessId = Guid.NewGuid();
        var owner = NewUser("owner@example.test", "Owner", accountTier: "business");
        var employee = NewUser("employee@example.test", "Employee");
        var inactiveEmployee = NewUser("inactive@example.test", "Inactive", isActive: false);

        database.Db.Users.AddRange(owner, employee, inactiveEmployee);
        database.Db.UserBusinessAccesses.AddRange(
            new UserBusinessAccess
            {
                UserId = owner.Id,
                BusinessTypeId = 1,
                RoleId = 2,
                BusinessEntityId = businessId
            },
            new UserBusinessAccess
            {
                UserId = employee.Id,
                BusinessTypeId = 1,
                RoleId = 3,
                BusinessEntityId = businessId
            },
            new UserBusinessAccess
            {
                UserId = employee.Id,
                BusinessTypeId = 5,
                RoleId = 3,
                BusinessEntityId = businessId
            },
            new UserBusinessAccess
            {
                UserId = inactiveEmployee.Id,
                BusinessTypeId = 1,
                RoleId = 3,
                BusinessEntityId = businessId
            });
        await database.Db.SaveChangesAsync();

        var accounts = await new UserService(database.Db).GetAllUsersAsync();

        var listedOwner = Assert.Single(accounts, account => account.Id == owner.Id);
        Assert.Equal("business", listedOwner.AccountTier);
        Assert.Equal(2, listedOwner.ActiveLinkedUsers);
        var ownerAccess = Assert.Single(listedOwner.BusinessAccesses);
        Assert.Equal("bakery", ownerAccess.BusinessTypeSlug);
        Assert.Equal("Padarias, Pastelarias e Restaurantes", ownerAccess.BusinessTypeName);
        Assert.Equal("owner", ownerAccess.Role);
        Assert.Equal(businessId, ownerAccess.BusinessEntityId);

        var listedEmployee = Assert.Single(accounts, account => account.Id == employee.Id);
        Assert.Equal(0, listedEmployee.ActiveLinkedUsers);
        Assert.Equal(2, listedEmployee.BusinessAccesses.Count);
    }

    private static User NewUser(
        string email, string fullName, bool isActive = true, string accountTier = "basic")
        => new()
        {
            Email = email,
            FullName = fullName,
            PasswordHash = "test-hash",
            IsActive = isActive,
            AccountTier = accountTier
        };
}
