using System.Security.Claims;
using OrderApi.Authorization;
using OrderApi.Services.Interfaces;

namespace OrderApi.Endpoints;

public static class DashboardEndpoints
{
    public static void MapDashboardEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/dashboard")
            .WithTags("Dashboard")
            .RequireAuthorization();

        group.MapGet("/users/activity/today", async (
            ClaimsPrincipal user,
            DateOnly? date,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewActivity,
                () => dashboardService.GetUserActivityTodayAsync(date));
        });

        var overviewGroup = app.MapGroup("/api/dashboard/orders/overview")
            .WithTags("DashboardOverview")
            .RequireAuthorization();

        overviewGroup.MapGet("/today", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(0);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersOverview,
                () => dashboardService.GetOrderOverviewAsync(range.StartDate, range.EndDate));
        });

        overviewGroup.MapGet("/yesterday", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(1);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersOverview,
                () => dashboardService.GetOrderOverviewAsync(range.StartDate, range.EndDate));
        });

        overviewGroup.MapGet("/7-days", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(6);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersOverview,
                () => dashboardService.GetOrderOverviewAsync(range.StartDate, range.EndDate));
        });

        overviewGroup.MapGet("/30-days", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(29);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersOverview,
                () => dashboardService.GetOrderOverviewAsync(range.StartDate, range.EndDate));
        });

        overviewGroup.MapGet("/custom", async (
            ClaimsPrincipal user,
            DateOnly startDate,
            DateOnly endDate,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersOverview,
                () => dashboardService.GetOrderOverviewAsync(startDate, endDate));
        });

        overviewGroup.MapGet("/daily/{date}", async (
            ClaimsPrincipal user,
            DateOnly date,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersOverview,
                () => dashboardService.GetOrderOverviewDailySummariesAsync(date, date));
        });

        var cancelGroup = app.MapGroup("/api/dashboard/orders/cancel")
            .WithTags("DashboardCancel")
            .RequireAuthorization();

        cancelGroup.MapGet("/today", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(0);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersCancel,
                () => dashboardService.GetOrderCancelDashboardAsync(range.StartDate, range.EndDate));
        });

        cancelGroup.MapGet("/yesterday", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(1);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersCancel,
                () => dashboardService.GetOrderCancelDashboardAsync(range.StartDate, range.EndDate));
        });

        cancelGroup.MapGet("/7-days", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(6);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersCancel,
                () => dashboardService.GetOrderCancelDashboardAsync(range.StartDate, range.EndDate));
        });

        cancelGroup.MapGet("/30-days", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(29);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersCancel,
                () => dashboardService.GetOrderCancelDashboardAsync(range.StartDate, range.EndDate));
        });

        cancelGroup.MapGet("/custom", async (
            ClaimsPrincipal user,
            DateOnly startDate,
            DateOnly endDate,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersCancel,
                () => dashboardService.GetOrderCancelDashboardAsync(startDate, endDate));
        });

        cancelGroup.MapGet("/daily/{date}", async (
            ClaimsPrincipal user,
            DateOnly date,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersCancel,
                () => dashboardService.GetOrderCancelDashboardAsync(date, date, includeDailyCancelOrders: true));
        });

        var shipmentGroup = app.MapGroup("/api/dashboard/orders/shipment")
            .WithTags("DashboardShipment")
            .RequireAuthorization();

        shipmentGroup.MapGet("/today", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(0);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersShipment,
                () => dashboardService.GetOrderShipmentDashboardAsync(range.StartDate, range.EndDate));
        });

        shipmentGroup.MapGet("/yesterday", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(1);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersShipment,
                () => dashboardService.GetOrderShipmentDashboardAsync(range.StartDate, range.EndDate));
        });

        shipmentGroup.MapGet("/7-days", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(6);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersShipment,
                () => dashboardService.GetOrderShipmentDashboardAsync(range.StartDate, range.EndDate));
        });

        shipmentGroup.MapGet("/30-days", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(29);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersShipment,
                () => dashboardService.GetOrderShipmentDashboardAsync(range.StartDate, range.EndDate));
        });

        shipmentGroup.MapGet("/custom", async (
            ClaimsPrincipal user,
            DateOnly startDate,
            DateOnly endDate,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersShipment,
                () => dashboardService.GetOrderShipmentDashboardAsync(startDate, endDate));
        });

        var shipmentTransportModeGroup = app.MapGroup("/api/dashboard/orders/shipment/by-transport-mode")
            .WithTags("DashboardShipmentByTransportMode")
            .RequireAuthorization();

        shipmentTransportModeGroup.MapGet("/today", async (
            ClaimsPrincipal user,
            string? transportMode,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(0);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersShipment,
                () => dashboardService.GetOrderShipmentTransportModeDashboardAsync(range.StartDate, range.EndDate, transportMode));
        });

        shipmentTransportModeGroup.MapGet("/yesterday", async (
            ClaimsPrincipal user,
            string? transportMode,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(1);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersShipment,
                () => dashboardService.GetOrderShipmentTransportModeDashboardAsync(range.StartDate, range.EndDate, transportMode));
        });

        shipmentTransportModeGroup.MapGet("/7-days", async (
            ClaimsPrincipal user,
            string? transportMode,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(6);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersShipment,
                () => dashboardService.GetOrderShipmentTransportModeDashboardAsync(range.StartDate, range.EndDate, transportMode));
        });

        shipmentTransportModeGroup.MapGet("/30-days", async (
            ClaimsPrincipal user,
            string? transportMode,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(29);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersShipment,
                () => dashboardService.GetOrderShipmentTransportModeDashboardAsync(range.StartDate, range.EndDate, transportMode));
        });

        shipmentTransportModeGroup.MapGet("/custom", async (
            ClaimsPrincipal user,
            DateOnly startDate,
            DateOnly endDate,
            string? transportMode,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersShipment,
                () => dashboardService.GetOrderShipmentTransportModeDashboardAsync(startDate, endDate, transportMode));
        });

        var emailGroup = app.MapGroup("/api/dashboard/email")
            .WithTags("DashboardEmail")
            .RequireAuthorization("Admin");

        emailGroup.MapPost("/daily", async (
            DateOnly? reportDate,
            IDashboardEmailDeliveryService dashboardEmailDeliveryService,
            CancellationToken cancellationToken) =>
        {
            var result = await dashboardEmailDeliveryService.SendDailyOverviewAsync(reportDate, cancellationToken);
            return Results.Ok(result);
        });

        var userWorkGroup = app.MapGroup("/api/dashboard/users/work")
            .WithTags("DashboardUserWork")
            .RequireAuthorization();

        userWorkGroup.MapGet("/today", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(0);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersUsers,
                () => dashboardService.GetUserWorkRoleDashboardAsync(range.StartDate, range.EndDate));
        });

        userWorkGroup.MapGet("/yesterday", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(1);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersUsers,
                () => dashboardService.GetUserWorkRoleDashboardAsync(range.StartDate, range.EndDate));
        });

        userWorkGroup.MapGet("/7-days", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(6);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersUsers,
                () => dashboardService.GetUserWorkRoleDashboardAsync(range.StartDate, range.EndDate));
        });

        userWorkGroup.MapGet("/30-days", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(29);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersUsers,
                () => dashboardService.GetUserWorkRoleDashboardAsync(range.StartDate, range.EndDate));
        });

        userWorkGroup.MapGet("/custom", async (
            ClaimsPrincipal user,
            DateOnly startDate,
            DateOnly endDate,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersUsers,
                () => dashboardService.GetUserWorkRoleDashboardAsync(startDate, endDate));
        });

        var lineGroup = app.MapGroup("/api/dashboard/orders/line")
            .WithTags("DashboardLine")
            .RequireAuthorization();

        lineGroup.MapGet("/today", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(0);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersLine,
                () => dashboardService.GetOrderLineDashboardAsync(range.StartDate, range.EndDate));
        });

        lineGroup.MapGet("/yesterday", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(1);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersLine,
                () => dashboardService.GetOrderLineDashboardAsync(range.StartDate, range.EndDate));
        });

        lineGroup.MapGet("/7-days", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(6);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersLine,
                () => dashboardService.GetOrderLineDashboardAsync(range.StartDate, range.EndDate));
        });

        lineGroup.MapGet("/30-days", async (
            ClaimsPrincipal user,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(29);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersLine,
                () => dashboardService.GetOrderLineDashboardAsync(range.StartDate, range.EndDate));
        });

        lineGroup.MapGet("/custom", async (
            ClaimsPrincipal user,
            DateOnly startDate,
            DateOnly endDate,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersLine,
                () => dashboardService.GetOrderLineDashboardAsync(startDate, endDate));
        });

        var lineDailyGroup = app.MapGroup("/api/dashboard/orders/line/daily/{line}")
            .WithTags("DashboardLineDaily")
            .RequireAuthorization();

        lineDailyGroup.MapGet("/today", async (
            ClaimsPrincipal user,
            string line,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(0);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersLineDaily,
                () => dashboardService.GetOrderLineDailyDashboardAsync(line, range.StartDate, range.EndDate));
        });

        lineDailyGroup.MapGet("/yesterday", async (
            ClaimsPrincipal user,
            string line,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(1);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersLineDaily,
                () => dashboardService.GetOrderLineDailyDashboardAsync(line, range.StartDate, range.EndDate));
        });

        lineDailyGroup.MapGet("/7-days", async (
            ClaimsPrincipal user,
            string line,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(6);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersLineDaily,
                () => dashboardService.GetOrderLineDailyDashboardAsync(line, range.StartDate, range.EndDate));
        });

        lineDailyGroup.MapGet("/30-days", async (
            ClaimsPrincipal user,
            string line,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(29);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersLineDaily,
                () => dashboardService.GetOrderLineDailyDashboardAsync(line, range.StartDate, range.EndDate));
        });

        lineDailyGroup.MapGet("/custom", async (
            ClaimsPrincipal user,
            string line,
            DateOnly startDate,
            DateOnly endDate,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersLineDaily,
                () => dashboardService.GetOrderLineDailyDashboardAsync(line, startDate, endDate));
        });

        var departmentGroup = app.MapGroup("/api/dashboard/users/by-department")
            .WithTags("DashboardUsersByDepartment")
            .RequireAuthorization();

        departmentGroup.MapGet("/today", async (
            ClaimsPrincipal user,
            string? departmentName,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(0);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersUsers,
                () => dashboardService.GetOrderDepartmentDashboardAsync(range.StartDate, range.EndDate, departmentName));
        });

        departmentGroup.MapGet("/yesterday", async (
            ClaimsPrincipal user,
            string? departmentName,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(1);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersUsers,
                () => dashboardService.GetOrderDepartmentDashboardAsync(range.StartDate, range.EndDate, departmentName));
        });

        departmentGroup.MapGet("/7-days", async (
            ClaimsPrincipal user,
            string? departmentName,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(6);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersUsers,
                () => dashboardService.GetOrderDepartmentDashboardAsync(range.StartDate, range.EndDate, departmentName));
        });

        departmentGroup.MapGet("/30-days", async (
            ClaimsPrincipal user,
            string? departmentName,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            var range = GetBangkokDateRange(29);
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersUsers,
                () => dashboardService.GetOrderDepartmentDashboardAsync(range.StartDate, range.EndDate, departmentName));
        });

        departmentGroup.MapGet("/custom", async (
            ClaimsPrincipal user,
            DateOnly startDate,
            DateOnly endDate,
            string? departmentName,
            IDashboardService dashboardService,
            ICurrentUserPermissionService permissionService) =>
        {
            return await DashboardResultAsync(
                user,
                permissionService,
                PermissionCatalog.DashboardViewOrdersUsers,
                () => dashboardService.GetOrderDepartmentDashboardAsync(startDate, endDate, departmentName));
        });

    }

    private static DateOnly GetBangkokToday()
    {
        var timeZone = ResolveBangkokTimeZone();
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone));
    }

    private static (DateOnly StartDate, DateOnly EndDate) GetBangkokDateRange(int daysBeforeToday)
    {
        var today = GetBangkokToday();
        var startDate = daysBeforeToday == 1
            ? today.AddDays(-1)
            : today.AddDays(-daysBeforeToday);

        var endDate = daysBeforeToday == 1
            ? startDate
            : today;

        return (startDate, endDate);
    }

    private static async Task<IResult> DashboardResultAsync<T>(
        ClaimsPrincipal user,
        ICurrentUserPermissionService permissionService,
        string permissionKey,
        Func<Task<T>> load)
    {
        if (!CanAccessDashboard(user, permissionService, permissionKey))
        {
            return Results.Forbid();
        }

        var result = await load();
        return Results.Ok(result);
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

    private static bool CanAccessDashboard(
        ClaimsPrincipal user,
        ICurrentUserPermissionService permissionService,
        string permissionKey)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return false;
        }

        var roleName = ResolveRoleName(user);
        if (AccessRoles.IsAdmin(roleName))
        {
            return true;
        }

        return permissionService.HasPermission(permissionKey);
    }

    private static string ResolveRoleName(ClaimsPrincipal user)
    {
        return AccessRoles.ResolveBestRoleName(user);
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
}
