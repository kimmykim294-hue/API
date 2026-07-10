using System.Security.Claims;
using OrderApi.Models;

namespace OrderApi.Authorization;

public static class AccessRoles
{
    public const string Admin = "Admin";
    public const string SuperAdmin = "SuperAdmin";
    public const string SystemAdmin = "SystemAdmin";
    public const string Engineer = "Engineer";
    public const string Supervisor = "Supervisor";
    public const string Operator = "Operator";
    private static readonly string[] RoleClaimTypes =
    [
        ClaimTypes.Role,
        "role",
        "roles"
    ];

    public static bool IsAdmin(string? roleName)
    {
        var roleFamily = GetRoleFamily(roleName);
        return string.Equals(roleFamily, Admin, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(roleFamily, SuperAdmin, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(roleFamily, SystemAdmin, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsAdmin(AppUser? profile)
    {
        return profile != null && IsAdmin(profile.RoleName);
    }

    public static bool IsSupervisor(string? roleName)
    {
        return string.Equals(GetRoleFamily(roleName), Supervisor, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsOperator(string? roleName)
    {
        return string.Equals(GetRoleFamily(roleName), Operator, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsEngineer(string? roleName)
    {
        return string.Equals(GetRoleFamily(roleName), Engineer, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsInDepartment(AppUser? profile, string departmentName)
    {
        return profile != null &&
               IsInDepartment(GetDepartmentName(profile), departmentName);
    }

    public static string? GetDepartmentName(AppUser? profile)
    {
        if (profile == null)
        {
            return null;
        }

        return !string.IsNullOrWhiteSpace(profile.Department?.DepartmentName)
            ? profile.Department.DepartmentName.Trim()
            : GetDepartmentFromRole(profile.RoleName);
    }

    public static bool IsInDepartment(string? departmentName, string targetDepartmentName)
    {
        var normalizedDepartmentName = NormalizeDepartmentName(departmentName) ?? departmentName?.Trim();
        var normalizedTargetDepartmentName = NormalizeDepartmentName(targetDepartmentName) ?? targetDepartmentName?.Trim();

        if (string.IsNullOrWhiteSpace(normalizedDepartmentName) ||
            string.IsNullOrWhiteSpace(normalizedTargetDepartmentName))
        {
            return false;
        }

        return string.Equals(
            normalizedDepartmentName,
            normalizedTargetDepartmentName,
            StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsOperatorInDepartment(AppUser? profile, string departmentName)
    {
        return profile != null &&
               IsOperator(profile.RoleName) &&
               IsInDepartment(profile, departmentName);
    }

    public static bool IsSupervisorInDepartment(AppUser? profile, string departmentName)
    {
        return profile != null &&
               IsSupervisor(profile.RoleName) &&
               IsInDepartment(profile, departmentName);
    }

    public static bool IsSupervisorInDepartment(string? roleName, string? departmentName, string targetDepartmentName)
    {
        return IsSupervisor(roleName) &&
               (IsInDepartment(departmentName, targetDepartmentName) ||
                IsInDepartment(GetDepartmentFromRole(roleName), targetDepartmentName));
    }

    public static bool IsOperatorInDepartment(string? roleName, string? departmentName, string targetDepartmentName)
    {
        return IsOperator(roleName) &&
               (IsInDepartment(departmentName, targetDepartmentName) ||
                IsInDepartment(GetDepartmentFromRole(roleName), targetDepartmentName));
    }

    public static string? GetRoleFamily(string? roleName)
    {
        if (string.IsNullOrWhiteSpace(roleName))
        {
            return null;
        }

        foreach (var token in SplitRoleTokens(roleName))
        {
            if (string.Equals(token, SystemAdmin, StringComparison.OrdinalIgnoreCase))
            {
                return SystemAdmin;
            }

            if (string.Equals(token, SuperAdmin, StringComparison.OrdinalIgnoreCase))
            {
                return SuperAdmin;
            }

            if (string.Equals(token, Admin, StringComparison.OrdinalIgnoreCase))
            {
                return Admin;
            }

            if (string.Equals(token, Supervisor, StringComparison.OrdinalIgnoreCase))
            {
                return Supervisor;
            }

            if (string.Equals(token, Operator, StringComparison.OrdinalIgnoreCase))
            {
                return Operator;
            }

            if (string.Equals(token, Engineer, StringComparison.OrdinalIgnoreCase))
            {
                return Engineer;
            }
        }

        return roleName.Trim();
    }

    public static string? GetDepartmentFromRole(string? roleName)
    {
        if (string.IsNullOrWhiteSpace(roleName))
        {
            return null;
        }

        foreach (var token in SplitRoleTokens(roleName))
        {
            var departmentName = NormalizeDepartmentName(token);
            if (!string.IsNullOrWhiteSpace(departmentName))
            {
                return departmentName;
            }
        }

        return null;
    }

    public static string NormalizeRoleName(string? roleName)
    {
        if (string.IsNullOrWhiteSpace(roleName))
        {
            return string.Empty;
        }

        var roleFamily = GetRoleFamily(roleName);
        if (string.IsNullOrWhiteSpace(roleFamily))
        {
            return roleName.Trim();
        }

        if (IsAdmin(roleFamily))
        {
            return roleFamily;
        }

        var departmentName = GetDepartmentFromRole(roleName);
        return string.IsNullOrWhiteSpace(departmentName)
            ? roleFamily
            : $"{roleFamily}_{departmentName}";
    }

    public static string ResolveBestRoleName(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return string.Empty;
        }

        return ResolveBestRoleName(GetRoleClaimValues(user));
    }

    public static string ResolveBestRoleName(IEnumerable<string> roleNames)
    {
        var candidates = roleNames
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => new
            {
                Raw = x.Trim(),
                Normalized = NormalizeRoleName(x)
            })
            .Where(x => !string.IsNullOrWhiteSpace(x.Normalized))
            .GroupBy(x => x.Normalized, StringComparer.OrdinalIgnoreCase)
            .Select(x => x.First())
            .OrderByDescending(x => GetRolePriority(x.Raw, x.Normalized))
            .ToList();

        return candidates.Count == 0
            ? string.Empty
            : candidates[0].Normalized;
    }

    public static string? NormalizeDepartmentName(string? departmentName)
    {
        if (string.IsNullOrWhiteSpace(departmentName))
        {
            return null;
        }

        var normalized = departmentName.Trim();
        return normalized.ToUpperInvariant() switch
        {
            "PRODUCTION" => "Production",
            "WIP" => "WIP",
            "WORKINPROCESS" => "WIP",
            "WORK_IN_PROCESS" => "WIP",
            "BUSRUN" => "Busrun",
            "WAREHOUSE" => "Warehouse",
            "SMT" => "SMT",
            "STM" => "SMT",
            "PTM" => "PTM",
            "IE" => "IE",
            "AE" => "AE",
            "ME" => "ME",
            _ => null
        };
    }

    private static IEnumerable<string> GetRoleClaimValues(ClaimsPrincipal user)
    {
        foreach (var claim in user.Claims.Where(claim =>
                     RoleClaimTypes.Contains(claim.Type, StringComparer.OrdinalIgnoreCase)))
        {
            foreach (var value in SplitRoleClaimValue(claim.Value))
            {
                yield return value;
            }
        }
    }

    private static IEnumerable<string> SplitRoleClaimValue(string? claimValue)
    {
        if (string.IsNullOrWhiteSpace(claimValue))
        {
            yield break;
        }

        var trimmed = claimValue.Trim().Trim('[', ']');
        foreach (var value in trimmed.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var roleName = value.Trim().Trim('"', '\'');
            if (!string.IsNullOrWhiteSpace(roleName))
            {
                yield return roleName;
            }
        }
    }

    private static IReadOnlyCollection<string> SplitRoleTokens(string roleName)
    {
        return roleName
            .Split(['_', '-', ' ', '.', ':'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToArray();
    }

    private static int GetRolePriority(string rawRoleName, string normalizedRoleName)
    {
        var score = 0;
        if (IsAdmin(normalizedRoleName))
        {
            score += 1000;
        }

        if (rawRoleName.StartsWith("OMS_", StringComparison.OrdinalIgnoreCase))
        {
            score += 100;
        }

        if (!string.IsNullOrWhiteSpace(GetDepartmentFromRole(normalizedRoleName)))
        {
            score += 50;
        }

        var roleFamily = GetRoleFamily(normalizedRoleName);
        if (string.Equals(roleFamily, Supervisor, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(roleFamily, Operator, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(roleFamily, Engineer, StringComparison.OrdinalIgnoreCase))
        {
            score += 20;
        }

        return score;
    }
}
