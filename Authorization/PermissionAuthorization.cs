using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace PhoHuyenWeb.Authorization;

public static class AppPermissions
{
    public const string UsersRead = "users:read";
    public const string UsersCreate = "users:create";
    public const string UsersUpdate = "users:update";
    public const string UsersDelete = "users:delete";
    public const string PermissionsManage = "permissions:manage";
    public const string FoodsRead = "foods:read";
    public const string FoodsCreate = "foods:create";
    public const string FoodsUpdate = "foods:update";
    public const string FoodsDelete = "foods:delete";

    public static IReadOnlyList<string> All { get; } =
    [
        UsersRead,
        UsersCreate,
        UsersUpdate,
        UsersDelete,
        PermissionsManage,
        FoodsRead,
        FoodsCreate,
        FoodsUpdate,
        FoodsDelete
    ];

    public static IReadOnlyList<string> DefaultsForRole(string role) => role switch
    {
        "Admin" => All,
        "Seller" => [FoodsRead, FoodsCreate, FoodsUpdate],
        "Customer" => [FoodsRead],
        _ => throw new ArgumentOutOfRangeException(nameof(role), "Unknown application role.")
    };
}

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute : AuthorizeAttribute
{
    public RequirePermissionAttribute(string permission)
    {
        Policy = PermissionPolicyProvider.GetPolicyName(permission);
    }
}

public sealed class PermissionPolicyProvider : IAuthorizationPolicyProvider
{
    private const string PolicyPrefix = "permission:";
    private readonly DefaultAuthorizationPolicyProvider _fallbackProvider;

    public PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    {
        _fallbackProvider = new DefaultAuthorizationPolicyProvider(options);
    }

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() =>
        _fallbackProvider.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() =>
        _fallbackProvider.GetFallbackPolicyAsync();

    public Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith(PolicyPrefix, StringComparison.Ordinal))
            return _fallbackProvider.GetPolicyAsync(policyName);

        var permission = policyName[PolicyPrefix.Length..];
        var policy = new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionRequirement(permission))
            .Build();

        return Task.FromResult<AuthorizationPolicy?>(policy);
    }

    public static string GetPolicyName(string permission) => $"{PolicyPrefix}{permission}";
}

public sealed class PermissionAuthorizationHandler
    : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        PermissionRequirement requirement)
    {
        if (AppAccessClaims.IsAdmin(context.User) ||
            AppAccessClaims.GetPermissions(context.User)
                .Contains(requirement.Permission, StringComparer.Ordinal))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

public static class AppAccessClaims
{
    public static bool IsAdmin(ClaimsPrincipal principal)
    {
        if (principal.IsInRole("Admin"))
            return true;

        return principal.FindAll("role")
            .Any(claim => string.Equals(claim.Value, "Admin", StringComparison.OrdinalIgnoreCase));
    }

    public static IReadOnlyCollection<string> GetPermissions(ClaimsPrincipal principal)
    {
        var permissions = principal.FindAll("permission")
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .ToList();

        if (permissions.Count > 0)
            return permissions;

        var role = principal.FindFirst("role")?.Value
            ?? principal.FindFirst(ClaimTypes.Role)?.Value;

        return role switch
        {
            "Admin" => AppPermissions.All,
            "Seller" => AppPermissions.DefaultsForRole("Seller"),
            "Customer" => AppPermissions.DefaultsForRole("Customer"),
            _ => []
        };
    }
}
