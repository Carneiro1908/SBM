using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using SBM.BprApi.Data;

namespace SBM.BprApi.Middleware;

public sealed class BakeryTenantMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, BakeryDbContext db, IConfiguration configuration)
    {
        if (context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        if (context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null &&
            ReadGuid(context.Request.RouteValues, "businessId") is Guid publicBakeryId)
        {
            var publicBakeryExists = await db.Bakeries.AnyAsync(
                bakery => bakery.Id == publicBakeryId && bakery.IsActive,
                context.RequestAborted);
            if (!publicBakeryExists)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            await next(context);
            return;
        }

        if (context.User.HasClaim("platform_admin", "true"))
        {
            await next(context);
            return;
        }

        var routeValues = context.Request.RouteValues;
        var accessibleBusinessIds = ReadBusinessAccessIds(context.User, configuration);
        Guid? bakeryId = ReadGuid(routeValues, "businessId");
        if (bakeryId is null &&
            context.Request.Path.StartsWithSegments("/api/bpr"))
            bakeryId = ReadGuid(routeValues, "id");

        Guid? userId = null;
        if (Guid.TryParse(context.User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var parsedId))
            userId = parsedId;

        var allowed = false;
        if (bakeryId is not null && userId is not null)
        {
            allowed = await db.Bakeries.AnyAsync(bakery =>
                bakery.Id == bakeryId &&
                bakery.IsActive &&
                (bakery.OwnerUserId == userId ||
                 accessibleBusinessIds.Contains(bakery.Id) ||
                 db.StaffMembers.Any(staff =>
                     staff.BakeryId == bakery.Id &&
                     staff.UserId == userId &&
                     staff.IsActive)));
        }
        else if (userId is not null &&
                 ReadGuid(routeValues, "productId") is Guid productId)
        {
            allowed = await db.Products.AnyAsync(product =>
                product.Id == productId &&
                db.Bakeries.Any(bakery =>
                    bakery.Id == product.BakeryId &&
                    bakery.IsActive &&
                    (bakery.OwnerUserId == userId ||
                     accessibleBusinessIds.Contains(bakery.Id) ||
                     db.StaffMembers.Any(staff =>
                         staff.BakeryId == bakery.Id &&
                         staff.UserId == userId &&
                         staff.IsActive))));
        }
        else if (context.Request.Path.Equals("/api/bpr") ||
                 context.Request.Path.Equals("/api/bpr/"))
        {
            await next(context);
            return;
        }

        if (!allowed)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        await next(context);
    }

    private static Guid? ReadGuid(RouteValueDictionary values, string key)
        => values.TryGetValue(key, out var routeValue) &&
           Guid.TryParse(routeValue?.ToString(), out var value)
            ? value
            : null;

    private static Guid[] ReadBusinessAccessIds(ClaimsPrincipal principal, IConfiguration configuration)
    {
        var allowedBusinessTypes = configuration.GetSection("Tenant:AllowedBusinessTypeSlugs").Get<string[]>()
            ?.Where(slug => !string.IsNullOrWhiteSpace(slug)).ToHashSet(StringComparer.OrdinalIgnoreCase)
            ?? new HashSet<string>(["bakery", "pastry", "restaurant", "pequeno-restaurante"], StringComparer.OrdinalIgnoreCase);

        return principal.FindAll("business_access")
            .Select(claim => claim.Value.Split(':', 3))
            .Where(parts => parts.Length == 3 && allowedBusinessTypes.Contains(parts[0]))
            .Select(parts => Guid.TryParse(parts[2], out var id) ? id : Guid.Empty)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToArray();
    }
}
