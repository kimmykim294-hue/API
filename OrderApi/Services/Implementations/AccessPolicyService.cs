using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OrderApi.Authorization;
using OrderApi.Data;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.External.Warehouse;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class AccessPolicyService : IAccessPolicyService
{
    private static readonly TimeZoneInfo BangkokTimeZone = ResolveBangkokTimeZone();
    private readonly IUserLineScopeService _userLineScopeService;
    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly WarehouseApiOptions _warehouseApiOptions;
    private readonly ICurrentUserPermissionService _permissionService;

    public AccessPolicyService(
        IUserLineScopeService userLineScopeService,
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IOptions<WarehouseApiOptions> warehouseApiOptions,
        ICurrentUserPermissionService permissionService)
    {
        _userLineScopeService = userLineScopeService;
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _warehouseApiOptions = warehouseApiOptions.Value;
        _permissionService = permissionService;
    }

    public async Task<bool> IsScopeBypassedAsync(CancellationToken cancellationToken = default)
    {
        return await _userLineScopeService.IsScopeBypassedAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<string>> GetAccessibleDropoffStationsAsync(CancellationToken cancellationToken = default)
    {
        return await _userLineScopeService.GetAccessibleLinesAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<string>> GetAccessibleOrderLinesAsync(CancellationToken cancellationToken = default)
    {
        return await _userLineScopeService.GetAccessibleLinesAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<string>> GetAccessibleSubOrderLocationTypesAsync(CancellationToken cancellationToken = default)
    {
        var profile = await GetCurrentUserProfileAsync(cancellationToken);
        if (IsSubOrderVisibilityBypassed(profile))
        {
            return GetDistinctLocationTypes(
                LocationTypeMapper.Warehouse,
                LocationTypeMapper.Busrun,
                LocationTypeMapper.WorkInProcess,
                LocationTypeMapper.Production,
                LocationTypeMapper.Preassembly,
                LocationTypeMapper.Smt,
                LocationTypeMapper.Ptm);
        }

        return GetSubOrderVisibleLocationTypes(profile);
    }

    public Task<string?> GetCurrentUserAuthUserKeyAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(ResolveAuthUserKey());
    }

    public async Task<IReadOnlyCollection<string>> GetOrderCreationLocationTypesAsync(CancellationToken cancellationToken = default)
    {
        if (await IsCurrentUserAdminAsync(cancellationToken))
        {
            return GetDistinctLocationTypes(
                LocationTypeMapper.Warehouse,
                LocationTypeMapper.Busrun,
                LocationTypeMapper.WorkInProcess,
                LocationTypeMapper.Smt,
                LocationTypeMapper.Ptm,
                LocationTypeMapper.Production);
        }

        var configuredLocationTypes = new List<string>();

        async Task AddLocationTypeIfConfigured(string locationType, string permissionKey)
        {
            var configured = await TryGetConfiguredGrantAsync(permissionKey, cancellationToken);
            if (configured == true)
            {
                configuredLocationTypes.Add(locationType);
            }
        }

        await AddLocationTypeIfConfigured(LocationTypeMapper.WorkInProcess, PermissionCatalog.OrdersCreateLocationWip);
        await AddLocationTypeIfConfigured(LocationTypeMapper.Busrun, PermissionCatalog.OrdersCreateLocationBusrun);
        await AddLocationTypeIfConfigured(LocationTypeMapper.Warehouse, PermissionCatalog.OrdersCreateLocationWarehouse);
        await AddLocationTypeIfConfigured(LocationTypeMapper.Smt, PermissionCatalog.OrdersCreateLocationSmt);
        await AddLocationTypeIfConfigured(LocationTypeMapper.Ptm, PermissionCatalog.OrdersCreateLocationPtm);

        return GetDistinctLocationTypes(configuredLocationTypes.ToArray());
    }

    public async Task<bool> CanViewAllOrdersAsync(CancellationToken cancellationToken = default)
    {
        if (await IsCurrentUserAdminAsync(cancellationToken))
        {
            return true;
        }

        var profile = await GetCurrentUserProfileAsync(cancellationToken);
        if (IsDepartmentScopedOrderRole(profile))
        {
            return false;
        }

        var configured = await TryGetConfiguredGrantAsync(PermissionCatalog.OrdersViewAll, cancellationToken);
        if (configured.HasValue)
        {
            return configured.Value;
        }

        return false;
    }

    public async Task<bool> CanViewProductionPlansAsync(CancellationToken cancellationToken = default)
    {
        var configured = await TryGetConfiguredGrantAsync(PermissionCatalog.ProductionPlansView, cancellationToken);
        return configured == true;
    }

    public async Task<bool> CanUpdateProductionPlansAsync(CancellationToken cancellationToken = default)
    {
        var configured = await TryGetConfiguredGrantAsync(PermissionCatalog.ProductionPlansUpdate, cancellationToken);
        return configured == true;
    }

    public async Task<bool> ShouldRestrictOrdersToCreatedByCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var configured = await TryGetConfiguredGrantAsync(PermissionCatalog.OrdersViewCreatedByCurrentUser, cancellationToken);
        if (configured.HasValue)
        {
            return configured.Value;
        }

        return false;
    }

    public async Task<bool> CanViewOrdersByResponsibleLinesAsync(CancellationToken cancellationToken = default)
    {
        var configured = await TryGetConfiguredGrantAsync(PermissionCatalog.OrdersViewByResponsibleLines, cancellationToken);
        if (configured.HasValue)
        {
            return configured.Value;
        }

        return false;
    }

    public async Task<bool> CanViewOrderAsync(string dropoffStation, CancellationToken cancellationToken = default)
    {
        if (await CanViewAllOrdersAsync(cancellationToken))
        {
            return true;
        }

        if (!await CanViewOrdersByResponsibleLinesAsync(cancellationToken))
        {
            return false;
        }

        return await _userLineScopeService.CanAccessLineAsync(dropoffStation, cancellationToken);
    }

    public async Task<bool> CanCreateOrderAsync(string dropoffStation, DateTime? timeToUse = null, CancellationToken cancellationToken = default)
    {
        var result = await GetCreateOrderPolicyResultAsync(dropoffStation, timeToUse, cancellationToken);
        return result.IsAllowed;
    }

    public async Task<CreateOrderPolicyResult> GetCreateOrderPolicyResultAsync(string dropoffStation, DateTime? timeToUse = null, CancellationToken cancellationToken = default)
    {
        if (await IsCurrentUserAdminAsync(cancellationToken))
        {
            return CreateOrderPolicyResult.Allowed();
        }

        var profile = await GetCurrentUserProfileAsync(cancellationToken);
        var configured = await TryGetConfiguredGrantAsync(PermissionCatalog.OrdersCreate, cancellationToken);
        if (configured != true)
        {
            return CreateOrderPolicyResult.Denied("You do not have permission to create orders.");
        }

        if (OrderPermissionRules.IsWipSupervisor(profile))
        {
            return await GetRequestedTimeToUsePolicyResultAsync(timeToUse, cancellationToken);
        }

        if (IsProductionOperator(profile))
        {
            if (!await _userLineScopeService.CanAccessLineAsync(dropoffStation, cancellationToken))
            {
                return CreateOrderPolicyResult.Denied(
                    $"You do not have permission to create order for dropoff station '{dropoffStation}'.");
            }

            return await GetRequestedTimeToUsePolicyResultAsync(timeToUse, cancellationToken);
        }

        if (OrderPermissionRules.IsDepartmentScopedManagementRole(profile, "Busrun") ||
            OrderPermissionRules.IsDepartmentScopedManagementRole(profile, "Warehouse") ||
            OrderPermissionRules.IsDepartmentScopedManagementRole(profile, "SMT") ||
            OrderPermissionRules.IsDepartmentScopedManagementRole(profile, "PTM"))
        {
            return CreateOrderPolicyResult.Denied("You do not have permission to create orders.");
        }

        if (!OrderPermissionRules.IsWipSupervisor(profile) &&
            !await _userLineScopeService.CanAccessLineAsync(dropoffStation, cancellationToken))
        {
            return CreateOrderPolicyResult.Denied(
                $"You do not have permission to create order for dropoff station '{dropoffStation}'.");
        }

        return await GetRequestedTimeToUsePolicyResultAsync(timeToUse, cancellationToken);
    }

    public Task<bool> CanConfirmOrderAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_permissionService.HasPermission(PermissionCatalog.OrdersConfirm));
    }

    public async Task<bool> CanSubmitPreparingAsync(CancellationToken cancellationToken = default)
    {
        return await CanConfirmOrderAsync(cancellationToken);
    }

    public async Task<bool> CanConfirmSubOrderAsync(string locationType, CancellationToken cancellationToken = default)
    {
        if (await IsCurrentUserAdminAsync(cancellationToken))
        {
            return true;
        }

        var profile = await GetCurrentUserProfileAsync(cancellationToken);
        var permissionKey = GetConfirmPermissionKey(locationType);
        if (permissionKey == null ||
            await TryGetConfiguredGrantAsync(permissionKey, cancellationToken) != true)
        {
            return false;
        }

        if (OrderPermissionRules.IsWipSupervisor(profile))
        {
            return false;
        }

        if (OrderPermissionRules.IsWipOperator(profile))
        {
            return OrderPermissionRules.IsWipLocationType(locationType);
        }

        if (OrderPermissionRules.IsDepartmentScopedManagementRole(profile, "Busrun"))
        {
            return OrderPermissionRules.IsBusrunLocationType(locationType);
        }

        if (OrderPermissionRules.IsDepartmentScopedManagementRole(profile, "Warehouse"))
        {
            return string.Equals(LocationTypeMapper.ToPermissionKey(locationType), LocationTypeMapper.Warehouse, StringComparison.OrdinalIgnoreCase);
        }

        if (OrderPermissionRules.IsDepartmentScopedManagementRole(profile, "SMT"))
        {
            return string.Equals(LocationTypeMapper.ToPermissionKey(locationType), LocationTypeMapper.Smt, StringComparison.OrdinalIgnoreCase);
        }

        if (OrderPermissionRules.IsDepartmentScopedManagementRole(profile, "PTM"))
        {
            return string.Equals(LocationTypeMapper.ToPermissionKey(locationType), LocationTypeMapper.Ptm, StringComparison.OrdinalIgnoreCase);
        }

        return true;
    }

    public async Task<bool> CanSubmitSubOrderAsync(string locationType, CancellationToken cancellationToken = default)
    {
        if (await IsCurrentUserAdminAsync(cancellationToken))
        {
            return true;
        }

        var profile = await GetCurrentUserProfileAsync(cancellationToken);
        var permissionKey = GetSubmitPermissionKey(locationType);
        if (permissionKey == null ||
            await TryGetConfiguredGrantAsync(permissionKey, cancellationToken) != true)
        {
            return false;
        }

        if (OrderPermissionRules.IsWipSupervisor(profile))
        {
            return false;
        }

        if (OrderPermissionRules.IsWipOperator(profile))
        {
            return OrderPermissionRules.IsWipLocationType(locationType);
        }

        if (OrderPermissionRules.IsDepartmentScopedManagementRole(profile, "Busrun"))
        {
            return OrderPermissionRules.IsBusrunLocationType(locationType);
        }

        if (OrderPermissionRules.IsDepartmentScopedManagementRole(profile, "Warehouse"))
        {
            return string.Equals(LocationTypeMapper.ToPermissionKey(locationType), LocationTypeMapper.Warehouse, StringComparison.OrdinalIgnoreCase);
        }

        if (OrderPermissionRules.IsDepartmentScopedManagementRole(profile, "SMT"))
        {
            return string.Equals(LocationTypeMapper.ToPermissionKey(locationType), LocationTypeMapper.Smt, StringComparison.OrdinalIgnoreCase);
        }

        if (OrderPermissionRules.IsDepartmentScopedManagementRole(profile, "PTM"))
        {
            return string.Equals(LocationTypeMapper.ToPermissionKey(locationType), LocationTypeMapper.Ptm, StringComparison.OrdinalIgnoreCase);
        }

        return true;
    }

    public async Task<bool> CanCancelOrderAsync(CancellationToken cancellationToken = default)
    {
        var configured = await TryGetConfiguredGrantAsync(PermissionCatalog.OrdersCancel, cancellationToken);
        if (configured.HasValue)
        {
            return configured.Value;
        }

        return false;
    }

    public async Task<bool> CanManageWorkOrderLineAsync(string line, CancellationToken cancellationToken = default)
    {
        var configured = await TryGetConfiguredGrantAsync(PermissionCatalog.WorkOrdersManageLine, cancellationToken);
        if (configured.HasValue)
        {
            if (!configured.Value)
            {
                return false;
            }

            return await _userLineScopeService.IsCurrentUserManageableLineAsync(line, cancellationToken);
        }

        return false;
    }

    private async Task<AppUser?> GetCurrentUserProfileAsync(CancellationToken cancellationToken)
    {
        var authUserKey = ResolveAuthUserKey();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return null;
        }

        return await _context.AppUsers
            .AsNoTracking()
            .Include(x => x.Department)
            .FirstOrDefaultAsync(x => x.AuthUserKey == authUserKey && x.IsActive, cancellationToken);
    }

    private string? ResolveAuthUserKey()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        return GetFirstClaimValue(user,
            ClaimTypes.NameIdentifier,
            "sub",
            "preferred_username",
            "unique_name",
            ClaimTypes.Name,
            "name");
    }

    private Task<bool?> TryGetConfiguredGrantAsync(string permissionKey, CancellationToken cancellationToken)
    {
        return Task.FromResult<bool?>(_permissionService.HasPermission(permissionKey));
    }

    private async Task<bool> CanUseRequestedTimeToUseAsync(DateTime? timeToUse, CancellationToken cancellationToken)
    {
        var result = await GetRequestedTimeToUsePolicyResultAsync(timeToUse, cancellationToken);
        return result.IsAllowed;
    }

    private async Task<CreateOrderPolicyResult> GetRequestedTimeToUsePolicyResultAsync(DateTime? timeToUse, CancellationToken cancellationToken)
    {
        if (!timeToUse.HasValue)
        {
            return CreateOrderPolicyResult.Allowed();
        }

        var nowBangkok = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone);
        var requestedBangkok = ToBangkokDateTime(timeToUse.Value);
        if (requestedBangkok <= nowBangkok)
        {
            return CreateOrderPolicyResult.Denied(
                $"TimeToUse must be later than the current time. Current Bangkok time is {nowBangkok:yyyy-MM-dd HH:mm}, requested TimeToUse is {requestedBangkok:yyyy-MM-dd HH:mm}.");
        }

        var requestedDate = ToBangkokDate(timeToUse.Value);
        var today = DateOnly.FromDateTime(nowBangkok);
        var profile = await GetCurrentUserProfileAsync(cancellationToken);

        if (IsProductionOperator(profile))
        {
            return requestedDate == today
                ? CreateOrderPolicyResult.Allowed()
                : CreateOrderPolicyResult.Denied(
                    $"Production Operator can create orders for today only. Requested TimeToUse date is {requestedDate:yyyy-MM-dd}.");
        }

        if (requestedDate <= today)
        {
            return CreateOrderPolicyResult.Allowed();
        }

        var futureGrant = await TryGetConfiguredGrantAsync(PermissionCatalog.OrdersCreateFuture3Days, cancellationToken);
        var latestAllowedDate = today.AddDays(2);

        if (futureGrant == true && requestedDate <= latestAllowedDate)
        {
            return CreateOrderPolicyResult.Allowed();
        }

        return CreateOrderPolicyResult.Denied(
            $"You can create orders only within today, tomorrow, and the day after tomorrow. Requested TimeToUse date is {requestedDate:yyyy-MM-dd}; latest allowed date is {latestAllowedDate:yyyy-MM-dd}.");
    }

    private async Task<bool> IsCurrentUserAdminAsync(CancellationToken cancellationToken)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated == true && HasAdminRole(user))
        {
            return true;
        }

        var profile = await GetCurrentUserProfileAsync(cancellationToken);
        return AccessRoles.IsAdmin(profile?.RoleName);
    }

    private static string? GetFirstClaimValue(ClaimsPrincipal user, params string[] claimTypes)
    {
        foreach (var claimType in claimTypes)
        {
            var value = user.FindFirst(claimType)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }

    private static string? GetConfirmPermissionKey(string? locationType)
    {
        return NormalizeLocationType(locationType) switch
        {
            "WAREHOUSE" => PermissionCatalog.OrdersConfirmLocationWarehouse,
            "BUSRUN" => PermissionCatalog.OrdersConfirmLocationBusrun,
            "WORK_IN_PROCESS" => PermissionCatalog.OrdersConfirmLocationWip,
            "SMT" => PermissionCatalog.OrdersConfirmLocationSmt,
            "PTM" => PermissionCatalog.OrdersConfirmLocationPtm,
            _ => null
        };
    }

    private static string? GetSubmitPermissionKey(string? locationType)
    {
        return NormalizeLocationType(locationType) switch
        {
            "WAREHOUSE" => PermissionCatalog.OrdersSubmitLocationWarehouse,
            "BUSRUN" => PermissionCatalog.OrdersSubmitLocationBusrun,
            "WORK_IN_PROCESS" => PermissionCatalog.OrdersSubmitLocationWip,
            "SMT" => PermissionCatalog.OrdersSubmitLocationSmt,
            "PTM" => PermissionCatalog.OrdersSubmitLocationPtm,
            _ => null
        };
    }

    private static string NormalizeLocationType(string? value)
    {
        return LocationTypeMapper.ToPermissionKey(value);
    }

    private static bool HasAdminRole(ClaimsPrincipal user)
    {
        return user.IsInRole("Admin") ||
               user.IsInRole("SuperAdmin") ||
               user.IsInRole("SystemAdmin") ||
               user.Claims.Any(c =>
                   (c.Type == ClaimTypes.Role ||
                    string.Equals(c.Type, "role", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(c.Type, "roles", StringComparison.OrdinalIgnoreCase)) &&
                   AccessRoles.IsAdmin(c.Value));
    }

    private static bool IsProductionOperator(AppUser? profile)
    {
        return profile != null &&
               AccessRoles.IsOperator(profile.RoleName) &&
               AccessRoles.IsInDepartment(profile, "Production");
    }

    private static IReadOnlyCollection<string> GetRoleBasedOrderCreationLocationTypes(AppUser? profile)
    {
        if (OrderPermissionRules.IsProductionSupervisor(profile) || OrderPermissionRules.IsWipSupervisor(profile))
        {
            return GetDistinctLocationTypes(
                LocationTypeMapper.Busrun,
                LocationTypeMapper.Warehouse,
                LocationTypeMapper.Smt,
                LocationTypeMapper.Ptm);
        }

        if (IsProductionOperator(profile))
        {
            return GetDistinctLocationTypes(
                LocationTypeMapper.WorkInProcess);
        }

        return [];
    }

    private static bool IsSubOrderVisibilityBypassed(AppUser? profile)
    {
        if (AccessRoles.IsAdmin(profile))
        {
            return true;
        }

        return IsEngineerRoleOrDepartment(
            profile?.RoleName,
            AccessRoles.GetDepartmentName(profile));
    }

    private static bool IsDepartmentScopedOrderRole(AppUser? profile)
    {
        if (profile == null ||
            (!AccessRoles.IsOperator(profile.RoleName) &&
             !AccessRoles.IsSupervisor(profile.RoleName)))
        {
            return false;
        }

        var departmentName = AccessRoles.GetDepartmentName(profile);
        return string.Equals(departmentName, "Production", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(departmentName, "WIP", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(departmentName, "Warehouse", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(departmentName, "Busrun", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(departmentName, "SMT", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(departmentName, "PTM", StringComparison.OrdinalIgnoreCase);
    }

    private static IReadOnlyCollection<string> GetSubOrderVisibleLocationTypes(AppUser? profile)
    {
        if (profile == null)
        {
            return [];
        }

        var departmentName = AccessRoles.GetDepartmentName(profile);
        if (string.Equals(departmentName, "Warehouse", StringComparison.OrdinalIgnoreCase))
        {
            return [LocationTypeMapper.Warehouse];
        }

        if (string.Equals(departmentName, "WIP", StringComparison.OrdinalIgnoreCase))
        {
            return [LocationTypeMapper.WorkInProcess];
        }

        if (string.Equals(departmentName, "Busrun", StringComparison.OrdinalIgnoreCase))
        {
            return [LocationTypeMapper.Busrun];
        }

        if (string.Equals(departmentName, "PTM", StringComparison.OrdinalIgnoreCase))
        {
            return [LocationTypeMapper.Ptm];
        }

        if (string.Equals(departmentName, "SMT", StringComparison.OrdinalIgnoreCase))
        {
            return [LocationTypeMapper.Smt];
        }

        var locationTypes = new[] { "Warehouse", "Busrun", "Production", "SMT", "PTM" };
        return locationTypes
            .Where(locationType =>
                AccessRoles.IsOperatorInDepartment(profile, locationType) ||
                AccessRoles.IsSupervisorInDepartment(profile, locationType))
            .Select(NormalizeLocationType)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool IsEngineerRoleOrDepartment(string? roleName, string? departmentName)
    {
        if (string.Equals(departmentName, "IE", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(departmentName, "AE", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(departmentName, "Engineer", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(departmentName, "Engineering", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(roleName))
        {
            return false;
        }

        return string.Equals(roleName, "Engineer", StringComparison.OrdinalIgnoreCase) ||
               roleName.Contains("Engineer", StringComparison.OrdinalIgnoreCase) ||
               roleName.Contains("_IE", StringComparison.OrdinalIgnoreCase) ||
               roleName.Contains("IE_", StringComparison.OrdinalIgnoreCase) ||
               roleName.Contains("_AE", StringComparison.OrdinalIgnoreCase) ||
               roleName.Contains("AE_", StringComparison.OrdinalIgnoreCase);
    }

    private static DateOnly ToBangkokDate(DateTime value)
    {
        var utcValue = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            DateTimeKind.Unspecified => TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(value, DateTimeKind.Unspecified),
                BangkokTimeZone),
            _ => value
        };

        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcValue, BangkokTimeZone));
    }

    private static DateTime ToBangkokDateTime(DateTime value)
    {
        var utcValue = value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            DateTimeKind.Unspecified => TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(value, DateTimeKind.Unspecified),
                BangkokTimeZone),
            _ => value
        };

        return TimeZoneInfo.ConvertTimeFromUtc(utcValue, BangkokTimeZone);
    }

    private static TimeZoneInfo ResolveBangkokTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Bangkok");
        }
    }

    private string GetFallbackLocationType()
    {
        return string.IsNullOrWhiteSpace(_warehouseApiOptions.GetStockSummaryLocationType)
            ? "Warehouse"
            : _warehouseApiOptions.GetStockSummaryLocationType.Trim();
    }

    private static IReadOnlyCollection<string> GetDistinctLocationTypes(params string[] locationTypes)
    {
        return locationTypes
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
