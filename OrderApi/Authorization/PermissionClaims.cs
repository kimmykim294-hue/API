using System.Security.Claims;

namespace OrderApi.Authorization;

public static class PermissionClaims
{
    private static readonly string[] PermissionClaimTypes =
    [
        "permission",
        "permissions",
        "scope",
        "scp"
    ];

    public static bool HasPermission(ClaimsPrincipal? user, string permissionKey)
    {
        if (user?.Identity?.IsAuthenticated != true ||
            string.IsNullOrWhiteSpace(permissionKey))
        {
            return false;
        }

        if (HasAdminRole(user))
        {
            return true;
        }

        var normalizedPermissionKey = permissionKey.Trim();
        return user.Claims
            .Where(claim => PermissionClaimTypes.Contains(claim.Type, StringComparer.OrdinalIgnoreCase))
            .SelectMany(SplitClaimValues)
            .Any(value => string.Equals(value, normalizedPermissionKey, StringComparison.OrdinalIgnoreCase));
    }

    public static IReadOnlyCollection<string> GetPermissions(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return [];
        }

        return user.Claims
            .Where(claim => PermissionClaimTypes.Contains(claim.Type, StringComparer.OrdinalIgnoreCase))
            .SelectMany(SplitClaimValues)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static IEnumerable<string> SplitClaimValues(Claim claim)
    {
        if (string.IsNullOrWhiteSpace(claim.Value))
        {
            yield break;
        }

        foreach (var value in claim.Value.Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                yield return value;
            }
        }
    }

    private static bool HasAdminRole(ClaimsPrincipal user)
    {
        return AccessRoles.IsAdmin(AccessRoles.ResolveBestRoleName(user));
    }
}
