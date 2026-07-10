using OrderApi.Domain;
using OrderApi.Models;
using OrderApi.Services.Common;

namespace OrderApi.Authorization;

public static class OrderPermissionRules
{
    public static bool IsProductionSupervisor(AppUser? profile)
    {
        return AccessRoles.IsSupervisorInDepartment(profile, "Production");
    }

    public static bool IsWipSupervisor(AppUser? profile)
    {
        return AccessRoles.IsSupervisorInDepartment(profile, "WIP");
    }

    public static bool IsWipOperator(AppUser? profile)
    {
        return AccessRoles.IsOperatorInDepartment(profile, "WIP");
    }

    public static bool IsDepartmentWideOrderVisibilityOperator(AppUser? profile)
    {
        if (profile == null)
        {
            return false;
        }

        var departmentName = AccessRoles.GetDepartmentName(profile);
        if (!IsDepartmentScopedVisibilityDepartment(departmentName))
        {
            return false;
        }

        return AccessRoles.IsOperator(profile.RoleName) ||
               AccessRoles.IsSupervisor(profile.RoleName);
    }

    public static bool IsDepartmentScopedVisibilityDepartment(string? departmentName)
    {
        return string.Equals(departmentName, "Warehouse", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(departmentName, "Busrun", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(departmentName, "SMT", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(departmentName, "PTM", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsDepartmentScopedManagementRole(AppUser? profile, string departmentName)
    {
        if (profile == null)
        {
            return false;
        }

        return AccessRoles.IsOperatorInDepartment(profile, departmentName) ||
               AccessRoles.IsSupervisorInDepartment(profile, departmentName);
    }

    public static bool IsDepartmentScopedCancellationRole(AppUser? profile, string departmentName)
    {
        if (profile == null)
        {
            return false;
        }

        return AccessRoles.IsSupervisorInDepartment(profile, departmentName);
    }

    public static bool RequiresWipSupervisorPlanOnly(AppUser? profile, string? orderType)
    {
        return IsWipSupervisor(profile) && !OrderType.IsPlan(orderType);
    }

    public static bool CanViewArrivedNonMatchingSubOrder(AppUser? profile, OrderSubOrder subOrder)
    {
        var departmentName = AccessRoles.GetDepartmentName(profile);
        if (string.IsNullOrWhiteSpace(departmentName))
        {
            return false;
        }

        var hasArrivedLot = subOrder.SubItems
            .SelectMany(x => x.PrepareLots)
            .Any(x => string.Equals(x.Status, PrepareLotStatus.Arrived, StringComparison.OrdinalIgnoreCase));

        if (!hasArrivedLot)
        {
            return false;
        }

        if (IsWipDepartment(departmentName))
        {
            return !IsWipLocationType(subOrder.LocationType);
        }

        return false;
    }

    public static bool CanReceiveShipmentLot(
        AppUser? profile,
        OrderSubItemPrepareLot lot,
        string authUserKey,
        IReadOnlyCollection<string> accessibleLines)
    {
        if (profile == null)
        {
            return false;
        }

        var subOrder = lot.OrderSubItem?.OrderSubOrder;
        var order = subOrder?.Order;
        if (subOrder == null || order == null)
        {
            return false;
        }

        if (IsWipLocationType(subOrder.LocationType))
        {
            return (!string.IsNullOrWhiteSpace(authUserKey) &&
                    string.Equals(order.CreatedByAuthUserKey, authUserKey, StringComparison.OrdinalIgnoreCase)) ||
                   (IsProductionSupervisor(profile) && CanAccessLine(accessibleLines, order.Line));
        }

        var locationTypeAliases = GetDepartmentWideLocationTypeAliases(AccessRoles.GetDepartmentName(profile));
        return locationTypeAliases.Contains(
            LocationTypeMapper.ToPermissionKey(subOrder.LocationType),
            StringComparer.OrdinalIgnoreCase);
    }

    public static IReadOnlyCollection<string> GetDepartmentWideLocationTypeAliases(string? departmentName)
    {
        if (string.IsNullOrWhiteSpace(departmentName))
        {
            return [];
        }

        return departmentName.Trim() switch
        {
            "Warehouse" => [LocationTypeMapper.Warehouse],
            "Busrun" => [LocationTypeMapper.Busrun],
            "SMT" => [LocationTypeMapper.Smt],
            "PTM" => [LocationTypeMapper.Ptm],
            _ => []
        };
    }

    public static bool IsBusrunDepartment(string? departmentName)
    {
        return string.Equals(departmentName, "Busrun", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(departmentName, "BUSRUN", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsWipDepartment(string? departmentName)
    {
        return string.Equals(departmentName, "WIP", StringComparison.OrdinalIgnoreCase);
    }

    private static bool CanAccessLine(IReadOnlyCollection<string> accessibleLines, string? line)
    {
        if (accessibleLines.Count == 0)
        {
            return false;
        }

        var normalizedLine = LineNameNormalizer.NormalizeKey(line);
        return !string.IsNullOrWhiteSpace(normalizedLine) &&
               accessibleLines.Any(x => string.Equals(x, normalizedLine, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsBusrunLocationType(string? locationType)
    {
        return LocationTypeMapper.IsBusrun(locationType);
    }

    public static bool IsWipLocationType(string? locationType)
    {
        return string.Equals(LocationTypeMapper.ToOmsLocationType(locationType), LocationTypeMapper.WorkInProcess, StringComparison.OrdinalIgnoreCase);
    }
}
