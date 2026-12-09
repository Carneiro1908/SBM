using System.Text.RegularExpressions;
using SBM.AuthApi.Models;
using SBM.AuthApi.Services;

namespace SBM.AuthApi.Endpoints;

public static partial class AccountTierDefinitionEndpoints
{
    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    private static partial Regex TierCodePattern();

    public static void MapAccountTierDefinitionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/admin/users/tiers")
            .WithTags("Platform administration - Account tiers")
            .RequireAuthorization("admin");

        group.MapGet("/", async (IUserService service, CancellationToken ct) =>
            Results.Ok(await service.GetAccountTierDefinitionsAsync(ct)));

        group.MapPost("/", async (SaveAccountTierDefinitionRequest request, IUserService service, CancellationToken ct) =>
        {
            var errors = Validate(request);
            if (errors is not null)
                return Results.ValidationProblem(errors);
            if (!await service.SaveAccountTierDefinitionAsync(ToModel(request), create: true, ct))
                return Results.Conflict(new { error = "A tier with this code already exists." });
            return Results.Created($"/api/admin/users/tiers/{request.Code}", request);
        });

        group.MapPut("/{code}", async (string code, SaveAccountTierDefinitionRequest request, IUserService service, CancellationToken ct) =>
        {
            if (!string.Equals(code, request.Code, StringComparison.Ordinal))
                return Results.BadRequest(new { error = "The tier code in the route and body must match." });
            var errors = Validate(request);
            if (errors is not null)
                return Results.ValidationProblem(errors);
            return await service.SaveAccountTierDefinitionAsync(ToModel(request), create: false, ct)
                ? Results.NoContent()
                : Results.NotFound();
        });

        group.MapDelete("/{code}", async (string code, IUserService service, CancellationToken ct) =>
            await service.DeleteAccountTierDefinitionAsync(code, ct)
                ? Results.NoContent()
                : Results.Conflict(new { error = "The tier is assigned to an account or does not exist." }));
    }

    private static Dictionary<string, string[]>? Validate(SaveAccountTierDefinitionRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(request.Code) || request.Code.Length > 50 || !TierCodePattern().IsMatch(request.Code))
            errors["code"] = ["Use a lowercase code with letters, numbers, and hyphens."];
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > 100)
            errors["name"] = ["A name of at most 100 characters is required."];
        if (request.Classification is not ("commercial" or "custom"))
            errors["classification"] = ["Choose commercial or custom."];
        if (request.BusinessLimit < 1 || request.BusinessLimit > 100000)
            errors["businessLimit"] = ["Business limit must be between 1 and 100000."];
        if (request.UserLimit < 1 || request.UserLimit > 100000)
            errors["userLimit"] = ["User limit must be between 1 and 100000."];
        return errors.Count == 0 ? null : errors;
    }

    private static AccountTierDefinition ToModel(SaveAccountTierDefinitionRequest request) => new()
    {
        Code = request.Code,
        Name = request.Name,
        Classification = request.Classification,
        BusinessLimit = request.BusinessLimit,
        UserLimit = request.UserLimit,
    };

    public sealed record SaveAccountTierDefinitionRequest(
        string Code, string Name, string Classification,
        int BusinessLimit, int UserLimit);
}
