using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class DashboardService : IDashboardService
{
    private static readonly TimeSpan DashboardCacheDuration = TimeSpan.FromSeconds(60);
    private static readonly TimeZoneInfo BangkokTimeZone = ResolveBangkokTimeZone();
    private readonly AppDbContext _context;
    private readonly IOrderDailyOverviewRefreshService _orderDailyOverviewRefreshService;
    private readonly IUserWorkDashboardRefreshService _userWorkDashboardRefreshService;
    private readonly IMemoryCache _cache;

    public DashboardService(
        AppDbContext context,
        IOrderDailyOverviewRefreshService orderDailyOverviewRefreshService,
        IUserWorkDashboardRefreshService userWorkDashboardRefreshService,
        IMemoryCache cache)
    {
        _context = context;
        _orderDailyOverviewRefreshService = orderDailyOverviewRefreshService;
        _userWorkDashboardRefreshService = userWorkDashboardRefreshService;
        _cache = cache;
    }

    public Task<UserActivityTodayDashboardDto> GetUserActivityTodayAsync(DateOnly? date = null)
        => GetCachedDashboardAsync(
            $"dashboard:activity:{date?.ToString() ?? "today"}",
            () => GetUserActivityTodayCoreAsync(date));

    public Task<UserWorkRoleDashboardDto> GetUserWorkRoleDashboardAsync(DateOnly? startDate = null, DateOnly? endDate = null)
        => GetCachedDashboardAsync(
            $"dashboard:user-work:{startDate?.ToString() ?? "default"}:{endDate?.ToString() ?? "default"}",
            () => GetUserWorkRoleDashboardCoreAsync(startDate, endDate));

    private async Task<UserActivityTodayDashboardDto> GetUserActivityTodayCoreAsync(DateOnly? date = null)
    {
        var targetDate = date ?? DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
        var startLocal = targetDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var endLocal = startLocal.AddDays(1);
        var startUtc = TimeZoneInfo.ConvertTimeToUtc(startLocal, BangkokTimeZone);
        var endUtc = TimeZoneInfo.ConvertTimeToUtc(endLocal, BangkokTimeZone);

        var userProfiles = await _context.AppUsers
            .AsNoTracking()
            .Include(x => x.Department)
            .Select(x => new DepartmentUserProfileRow(
                x.Id,
                $"user:{x.Id}",
                x.AuthUserKey,
                x.DisplayName,
                x.RoleName,
                x.Department != null ? x.Department.DepartmentName : string.Empty))
            .ToListAsync();

        var profilesByKey = userProfiles
            .Where(x => !string.IsNullOrWhiteSpace(x.AuthUserKey))
            .ToDictionary(x => x.AuthUserKey, x => x, StringComparer.OrdinalIgnoreCase);
        var profilesByDisplayName = userProfiles
            .Where(x => !string.IsNullOrWhiteSpace(x.DisplayName))
            .GroupBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() == 1)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);

        var aggregates = new Dictionary<string, UserActivityAggregate>(StringComparer.OrdinalIgnoreCase);

        var completeStatus = OrderStatusMapper.ToDb(OrderStatus.COMPLETE);
        var cancelStatus = OrderStatusMapper.ToDb(OrderStatus.CANCEL);
        var preparingStatus = OrderStatusMapper.ToDb(OrderStatus.PREPARING);
        var shipmentStatus = OrderStatusMapper.ToDb(OrderStatus.SHIPMENT);
        var rejectStatus = OrderStatusMapper.ToDb(OrderStatus.REJECT);

        var createdRows = await _context.OrderSummarySnapshots
            .AsNoTracking()
            .Where(x => x.CreatedAt >= startUtc && x.CreatedAt < endUtc)
            .Select(x => new UserActivityCreatedOrderRow(
                x.OrderId,
                x.CreatedByAuthUserKey,
                x.CreatedByName,
                x.CurrentStatus,
                x.CreatedAt,
                x.TimeToUse,
                x.CompleteAt))
            .ToListAsync();

        foreach (var row in createdRows)
        {
            var profile = ResolveDepartmentUserProfile(
                row.CreatedByAuthUserKey,
                row.CreatedByName,
                string.Empty,
                string.Empty,
                profilesByKey,
                profilesByDisplayName);

            var aggregate = GetOrCreateUserActivityAggregate(aggregates, profile);
            aggregate.CreatedOrderIds.Add(row.OrderId);
            aggregate.TouchedOrderIds.Add(row.OrderId);
            aggregate.EventTimes.Add(row.CreatedAt);

            var normalizedStatus = NormalizeStatus(row.CurrentStatus);
            if (string.Equals(normalizedStatus, completeStatus, StringComparison.OrdinalIgnoreCase) &&
                row.TimeToUse.HasValue &&
                row.CompleteAt.HasValue)
            {
                aggregate.CompletedOrderIds.Add(row.OrderId);
                if (row.CompleteAt.Value <= row.TimeToUse.Value)
                {
                    aggregate.SuccessOrderIds.Add(row.OrderId);
                }
                else
                {
                    aggregate.LateOrderIds.Add(row.OrderId);
                }
            }
            else if (!string.Equals(normalizedStatus, cancelStatus, StringComparison.OrdinalIgnoreCase))
            {
                aggregate.NotCompleteOrderIds.Add(row.OrderId);
            }
        }

        var stepRows = await _context.OrderStepLogs
            .AsNoTracking()
            .Where(x => x.StepAt.HasValue && x.StepAt >= startUtc && x.StepAt < endUtc)
            .Select(x => new UserActivityStepRow(
                x.OrderId,
                x.SubOrderId,
                x.SubOrder != null ? x.SubOrder.SubOrderNo : null,
                x.StepName,
                x.ActionStatus,
                x.StepAt!.Value,
                x.ActionByAuthUserKey,
                x.ActionByName,
                x.ActionByRoleName,
                x.ActionByDepartmentName))
            .ToListAsync();

        foreach (var row in stepRows)
        {
            var profile = ResolveDepartmentUserProfile(
                row.AuthUserKey,
                row.DisplayName,
                row.RoleName,
                row.DepartmentName,
                profilesByKey,
                profilesByDisplayName);

            var aggregate = GetOrCreateUserActivityAggregate(aggregates, profile);
            aggregate.TouchedOrderIds.Add(row.OrderId);
            aggregate.EventTimes.Add(row.StepAt);

            var normalizedStepName = NormalizeStatus(row.StepName);

            if (string.Equals(normalizedStepName, preparingStatus, StringComparison.OrdinalIgnoreCase))
            {
                aggregate.PreparedOrderIds.Add(row.OrderId);
            }
            else if (string.Equals(normalizedStepName, completeStatus, StringComparison.OrdinalIgnoreCase))
            {
                aggregate.CompletedOrderIds.Add(row.OrderId);
            }
            else if (string.Equals(normalizedStepName, rejectStatus, StringComparison.OrdinalIgnoreCase))
            {
                aggregate.RejectedOrderIds.Add(row.OrderId);
            }
            else if (string.Equals(normalizedStepName, shipmentStatus, StringComparison.OrdinalIgnoreCase))
            {
                aggregate.ShippedOrderIds.Add(row.OrderId);
            }
        }

        var cancelRows = await _context.OrderStepLogs
            .AsNoTracking()
            .Where(x => x.StepAt.HasValue &&
                        x.StepAt >= startUtc &&
                        x.StepAt < endUtc &&
                        x.StepName == cancelStatus)
            .Select(x => new UserActivityCancelRow(
                $"order:{x.OrderId}",
                x.OrderId,
                x.ActionByAuthUserKey,
                x.ActionByName,
                x.ActionByRoleName,
                x.ActionByDepartmentName,
                x.StepAt!.Value))
            .ToListAsync();

        var cancelSnapshotRows = await _context.OrderSubOrders
            .AsNoTracking()
            .Where(x =>
                x.CancelAt.HasValue &&
                x.CancelAt >= startUtc &&
                x.CancelAt < endUtc &&
                x.CurrentStatus == cancelStatus)
            .Select(x => new UserActivityCancelRow(
                $"order:{x.OrderId}",
                x.OrderId,
                x.CancelByAuthUserKey ?? string.Empty,
                x.CancelByName ?? string.Empty,
                string.Empty,
                string.Empty,
                x.CancelAt!.Value))
            .ToListAsync();

        foreach (var row in cancelRows
                     .Concat(cancelSnapshotRows)
                     .GroupBy(x => x.ActionKey, StringComparer.OrdinalIgnoreCase)
                     .Select(group => group.OrderByDescending(x => x.StepAt).First()))
        {
            var profile = ResolveDepartmentUserProfile(
                row.AuthUserKey,
                row.DisplayName,
                row.RoleName,
                row.DepartmentName,
                profilesByKey,
                profilesByDisplayName);

            var aggregate = GetOrCreateUserActivityAggregate(aggregates, profile);
            aggregate.CancelledOrderIds.Add(row.OrderId);
            aggregate.TouchedOrderIds.Add(row.OrderId);
            aggregate.EventTimes.Add(row.StepAt);
        }

        var receiveRows = await (
                from lot in _context.OrderSubItemPrepareLots.AsNoTracking()
                join subItem in _context.OrderSubItems.AsNoTracking()
                    on lot.OrderSubItemId equals subItem.Id
                join subOrder in _context.OrderSubOrders.AsNoTracking()
                    on subItem.OrderSubOrderId equals subOrder.Id
                where lot.ReceivedAt.HasValue &&
                      lot.ReceivedAt.Value >= startUtc &&
                      lot.ReceivedAt.Value < endUtc
                select new UserActivityReceiveRow(
                    lot.Id,
                    lot.ReceivedByAuthUserKey,
                    lot.ReceivedBy,
                    lot.ReceivedAt!.Value,
                    subOrder.OrderId))
            .ToListAsync();

        foreach (var row in receiveRows)
        {
            var profile = ResolveDepartmentUserProfile(
                row.AuthUserKey,
                row.DisplayName,
                string.Empty,
                string.Empty,
                profilesByKey,
                profilesByDisplayName);

            var aggregate = GetOrCreateUserActivityAggregate(aggregates, profile);
            aggregate.ReceivedLotIds.Add(row.LotId);
            aggregate.TouchedOrderIds.Add(row.OrderId);
            aggregate.EventTimes.Add(row.ReceivedAt);
        }

        var manualShipmentRows = await (
                from lot in _context.OrderSubItemPrepareLots.AsNoTracking()
                join subItem in _context.OrderSubItems.AsNoTracking()
                    on lot.OrderSubItemId equals subItem.Id
                join subOrder in _context.OrderSubOrders.AsNoTracking()
                    on subItem.OrderSubOrderId equals subOrder.Id
                where lot.ShipmentAt.HasValue &&
                      lot.ShipmentAt.Value >= startUtc &&
                      lot.ShipmentAt.Value < endUtc &&
                      !string.IsNullOrWhiteSpace(lot.ShipmentId) &&
                      subOrder.TransportMode == TransportMode.Manual
                select new UserActivityManualShipmentRow(
                    lot.ShipmentId!,
                    lot.DeliveryBy,
                    lot.ShipmentAt!.Value,
                    subOrder.OrderId))
            .ToListAsync();

        foreach (var row in manualShipmentRows
                     .GroupBy(x => x.ShipmentId, StringComparer.OrdinalIgnoreCase)
                     .Select(group => group.OrderBy(x => x.ShipmentAt).First()))
        {
            var profile = ResolveDepartmentUserProfile(
                row.DeliveryBy,
                row.DeliveryBy,
                string.Empty,
                string.Empty,
                profilesByKey,
                profilesByDisplayName);

            var aggregate = GetOrCreateUserActivityAggregate(aggregates, profile);
            aggregate.ManualShipmentIds.Add(row.ShipmentId);
            aggregate.TouchedOrderIds.Add(row.OrderId);
            aggregate.EventTimes.Add(row.ShipmentAt);
        }

        var users = aggregates.Values
            .Select(BuildUserActivityTodayDto)
            .OrderByDescending(x => x.ActionCount)
            .ThenBy(x => x.DisplayName)
            .ToList();

        return new UserActivityTodayDashboardDto
        {
            Date = targetDate,
            UserCount = users.Count,
            TotalOrderCount = aggregates.Values.SelectMany(x => x.TouchedOrderIds).Distinct().Count(),
            TotalActionCount = users.Sum(x => x.ActionCount),
            TotalCreatedOrders = users.Sum(x => x.CreatedOrders),
            TotalSuccessOrders = users.Sum(x => x.SuccessOrders),
            TotalLateOrders = users.Sum(x => x.LateOrders),
            TotalNotCompleteOrders = users.Sum(x => x.NotCompleteOrders),
            TotalPreparedOrders = users.Sum(x => x.PreparedOrders),
            TotalCancelledOrders = users.Sum(x => x.CancelledOrders),
            TotalReceivedLots = users.Sum(x => x.ReceivedLots),
            TotalManualSentShipments = users.Sum(x => x.ManualSentShipments),
            Users = users
        };
    }

    private async Task<UserWorkRoleDashboardDto> GetUserWorkRoleDashboardCoreAsync(DateOnly? startDate = null, DateOnly? endDate = null)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
        var targetStartDate = startDate ?? today;
        var targetEndDate = endDate ?? targetStartDate;
        if (targetEndDate < targetStartDate)
        {
            (targetStartDate, targetEndDate) = (targetEndDate, targetStartDate);
        }

        var requestedDates = EnumerateDates(targetStartDate, targetEndDate).ToList();
        var refreshCutoff = DateTime.UtcNow - DashboardCacheDuration;
        var existingSummaries = await _context.UserWorkDailySummaries
            .AsNoTracking()
            .Where(x => x.SummaryDate >= targetStartDate && x.SummaryDate <= targetEndDate)
            .Select(x => new { x.SummaryDate, x.UpdatedAt })
            .ToListAsync();

        var existingDates = existingSummaries
            .Select(x => x.SummaryDate)
            .ToHashSet();
        var staleDates = existingSummaries
            .Where(x => x.UpdatedAt < refreshCutoff)
            .Select(x => x.SummaryDate)
            .Distinct()
            .ToList();
        var datesToRefresh = requestedDates
            .Where(x => !existingDates.Contains(x))
            .Concat(staleDates)
            .Distinct()
            .ToList();

        if (datesToRefresh.Count > 0)
        {
            await _userWorkDashboardRefreshService.RefreshDatesAsync(datesToRefresh);
        }

        var summaries = await _context.UserWorkDailySummaries
            .AsNoTracking()
            .Where(x => x.SummaryDate >= targetStartDate && x.SummaryDate <= targetEndDate)
            .ToListAsync();

        var roles = summaries
            .GroupBy(x => x.RoleGroup, StringComparer.OrdinalIgnoreCase)
            .Select(roleGroup =>
            {
                var roleRows = roleGroup.ToList();
                return new UserWorkRoleSummaryDto
                {
                    RoleGroup = roleGroup.Key,
                    ActiveUsers = roleRows
                        .Select(x => x.UserAuthUserKey)
                        .Where(x => !string.IsNullOrWhiteSpace(x))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count(),
                    TotalCount = roleRows.Sum(x => x.TotalCount),
                    OnTimeCount = roleRows.Sum(x => x.OnTimeCount),
                    LateCount = roleRows.Sum(x => x.LateCount),
                    PendingCount = roleRows.Sum(x => x.PendingCount),
                    Metrics = roleRows
                        .GroupBy(x => x.MetricType, StringComparer.OrdinalIgnoreCase)
                        .Select(metricGroup =>
                        {
                            var metricRows = metricGroup.ToList();
                            return new UserWorkMetricSummaryDto
                            {
                                MetricType = metricGroup.Key,
                                ActiveUsers = metricRows
                                    .Select(x => x.UserAuthUserKey)
                                    .Where(x => !string.IsNullOrWhiteSpace(x))
                                    .Distinct(StringComparer.OrdinalIgnoreCase)
                                    .Count(),
                                TotalCount = metricRows.Sum(x => x.TotalCount),
                                OnTimeCount = metricRows.Sum(x => x.OnTimeCount),
                                LateCount = metricRows.Sum(x => x.LateCount),
                                PendingCount = metricRows.Sum(x => x.PendingCount),
                                AvgDurationSeconds = WeightedAverageDuration(metricRows),
                                Users = metricRows
                                    .GroupBy(x => new
                                    {
                                        x.UserAuthUserKey,
                                        x.UserDisplayName,
                                        x.RoleName,
                                        x.DepartmentName
                                    })
                                    .Select(userGroup =>
                                    {
                                        var userRows = userGroup.ToList();
                                        return new UserWorkUserSummaryDto
                                        {
                                            UserAuthUserKey = userGroup.Key.UserAuthUserKey,
                                            UserDisplayName = userGroup.Key.UserDisplayName,
                                            RoleName = userGroup.Key.RoleName,
                                            DepartmentName = userGroup.Key.DepartmentName,
                                            TotalCount = userRows.Sum(x => x.TotalCount),
                                            OnTimeCount = userRows.Sum(x => x.OnTimeCount),
                                            LateCount = userRows.Sum(x => x.LateCount),
                                            PendingCount = userRows.Sum(x => x.PendingCount),
                                            AvgDurationSeconds = WeightedAverageDuration(userRows)
                                        };
                                    })
                                    .OrderByDescending(x => x.TotalCount)
                                    .ThenBy(x => x.UserDisplayName, StringComparer.OrdinalIgnoreCase)
                                    .Take(20)
                                    .ToList()
                            };
                        })
                        .OrderByDescending(x => x.TotalCount)
                        .ThenBy(x => x.MetricType, StringComparer.OrdinalIgnoreCase)
                        .ToList()
                };
            })
            .OrderByDescending(x => x.TotalCount)
            .ThenBy(x => x.RoleGroup, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new UserWorkRoleDashboardDto
        {
            StartDate = targetStartDate,
            EndDate = targetEndDate,
            TotalWorkSegments = summaries.Sum(x => x.TotalCount),
            Roles = roles
        };
    }

    public Task<OrderOverviewDashboardDto> GetOrderOverviewAsync(DateOnly? startDate = null, DateOnly? endDate = null)
        => GetCachedDashboardAsync(
            $"dashboard:overview:{startDate?.ToString() ?? "default"}:{endDate?.ToString() ?? "default"}",
            () => GetOrderOverviewCoreCachedAsync(startDate, endDate));

    private async Task<OrderOverviewDashboardDto> GetOrderOverviewCoreCachedAsync(DateOnly? startDate = null, DateOnly? endDate = null)
    {
        return await GetOrderOverviewCoreAsync(startDate, endDate, includeDailySummaries: false);
    }

    public Task<List<OrderOverviewDailySummaryDto>> GetOrderOverviewDailySummariesAsync(DateOnly? startDate = null, DateOnly? endDate = null)
        => GetCachedDashboardAsync(
            $"dashboard:overview-daily:{startDate?.ToString() ?? "default"}:{endDate?.ToString() ?? "default"}",
            () => GetOrderOverviewDailySummariesCoreAsync(startDate, endDate));

    private async Task<List<OrderOverviewDailySummaryDto>> GetOrderOverviewDailySummariesCoreAsync(DateOnly? startDate = null, DateOnly? endDate = null)
    {
        var overview = await GetOrderOverviewCoreAsync(startDate, endDate, includeDailySummaries: true);
        return overview.DailySummaries;
    }

    public Task<OrderCancelDashboardDto> GetOrderCancelDashboardAsync(DateOnly? startDate = null, DateOnly? endDate = null)
        => GetOrderCancelDashboardAsync(startDate, endDate, includeDailyCancelOrders: false);

    public Task<OrderCancelDashboardDto> GetOrderCancelDashboardAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        bool includeDailyCancelOrders = false)
        => GetCachedDashboardAsync(
            $"dashboard:cancel:{startDate?.ToString() ?? "default"}:{endDate?.ToString() ?? "default"}:{includeDailyCancelOrders}",
            () => GetOrderCancelDashboardCoreAsync(startDate, endDate, includeDailyCancelOrders));

    private async Task<OrderCancelDashboardDto> GetOrderCancelDashboardCoreAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        bool includeDailyCancelOrders = false)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
        var targetStartDate = startDate ?? today;
        var targetEndDate = endDate ?? targetStartDate;
        if (targetEndDate < targetStartDate)
        {
            (targetStartDate, targetEndDate) = (targetEndDate, targetStartDate);
        }

        var overviewSummaries = await GetSummariesWithFallbackAsync(targetStartDate, targetEndDate);
        var totalCancelOrders = await GetCancelOrderCountsByDateAsync(targetStartDate, targetEndDate);
        var cancelOrders = includeDailyCancelOrders
            ? await GetCancelOrderDetailsAsync(targetStartDate, targetEndDate)
            : [];
        var shipmentRows = await GetShipmentRowsAsync(targetStartDate, targetEndDate);
        var fleetOrders = shipmentRows.Count(x => string.Equals(x.TransportMode, TransportMode.Fleet, StringComparison.OrdinalIgnoreCase));

        return new OrderCancelDashboardDto
        {
            StartDate = targetStartDate,
            EndDate = targetEndDate,
            TotalOrders = overviewSummaries.Sum(x => x.TotalOrders),
            CompletedOnTime = overviewSummaries.Sum(x => x.CompletedOnTime),
            CompletedLate = overviewSummaries.Sum(x => x.CompletedLate),
            OrdersNotComplete = overviewSummaries.Sum(x => x.OrdersNotComplete),
            AmrOrders = overviewSummaries.Sum(x => x.AmrOrders),
            ManualOrders = overviewSummaries.Sum(x => x.ManualOrders),
            FleetOrders = fleetOrders,
            CancelOrders = overviewSummaries.Sum(x => x.CancelCount),
            TotalCancelOrders = totalCancelOrders,
            DailyCancelOrders = includeDailyCancelOrders ? cancelOrders : null
        };
    }

    public Task<OrderShipmentDashboardDto> GetOrderShipmentDashboardAsync(DateOnly? startDate = null, DateOnly? endDate = null)
        => GetCachedDashboardAsync(
            $"dashboard:shipment:{startDate?.ToString() ?? "default"}:{endDate?.ToString() ?? "default"}",
            () => GetOrderShipmentDashboardCoreAsync(startDate, endDate));

    private async Task<OrderShipmentDashboardDto> GetOrderShipmentDashboardCoreAsync(DateOnly? startDate = null, DateOnly? endDate = null)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
        var targetStartDate = startDate ?? today;
        var targetEndDate = endDate ?? targetStartDate;
        if (targetEndDate < targetStartDate)
        {
            (targetStartDate, targetEndDate) = (targetEndDate, targetStartDate);
        }

        var overviewSummaries = await GetSummariesWithFallbackAsync(targetStartDate, targetEndDate);
        var shipmentRows = await GetShipmentRowsAsync(targetStartDate, targetEndDate);
        var dailyShipments = BuildShipmentDailySummaries(targetStartDate, targetEndDate, shipmentRows);
        var fleetOrders = shipmentRows.Count(x => string.Equals(x.TransportMode, TransportMode.Fleet, StringComparison.OrdinalIgnoreCase));
        var cancelOrders = overviewSummaries.Sum(x => x.CancelCount);
        return new OrderShipmentDashboardDto
        {
            StartDate = targetStartDate,
            EndDate = targetEndDate,
            TotalOrders = overviewSummaries.Sum(x => x.TotalOrders),
            CompletedOnTime = overviewSummaries.Sum(x => x.CompletedOnTime),
            CompletedLate = overviewSummaries.Sum(x => x.CompletedLate),
            OrdersNotComplete = overviewSummaries.Sum(x => x.OrdersNotComplete),
            AmrOrders = overviewSummaries.Sum(x => x.AmrOrders),
            ManualOrders = overviewSummaries.Sum(x => x.ManualOrders),
            FleetOrders = fleetOrders,
            CancelOrders = cancelOrders,
            TotalShipments = dailyShipments.Sum(x => x.TotalShipments),
            AmrShipments = dailyShipments.Sum(x => x.AmrShipments),
            ManualShipments = dailyShipments.Sum(x => x.ManualShipments),
            FleetShipments = dailyShipments.Sum(x => x.FleetShipments),
            DailyShipment = dailyShipments
        };
    }

    public Task<OrderShipmentTransportModeDashboardDto> GetOrderShipmentTransportModeDashboardAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        string? transportMode = null)
        => GetCachedDashboardAsync(
            $"dashboard:shipment:transport-mode:{startDate?.ToString() ?? "default"}:{endDate?.ToString() ?? "default"}:{NormalizeTransportModeFilter(transportMode)}",
            () => GetOrderShipmentTransportModeDashboardCoreAsync(startDate, endDate, transportMode));

    private async Task<OrderShipmentTransportModeDashboardDto> GetOrderShipmentTransportModeDashboardCoreAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        string? transportMode = null)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
        var targetStartDate = startDate ?? today;
        var targetEndDate = endDate ?? targetStartDate;
        if (targetEndDate < targetStartDate)
        {
            (targetStartDate, targetEndDate) = (targetEndDate, targetStartDate);
        }

        var normalizedTransportMode = NormalizeTransportModeFilter(transportMode);
        var shipmentRows = await GetShipmentRowsAsync(targetStartDate, targetEndDate, normalizedTransportMode);
        var dailyTransportModes = BuildShipmentTransportModeSummaries(targetStartDate, targetEndDate, shipmentRows);

        return new OrderShipmentTransportModeDashboardDto
        {
            StartDate = targetStartDate,
            EndDate = targetEndDate,
            TotalShipments = shipmentRows.Count,
            DailyTransportModes = dailyTransportModes
        };
    }

    public Task<OrderLineDashboardDto> GetOrderLineDashboardAsync(DateOnly? startDate = null, DateOnly? endDate = null)
        => GetCachedDashboardAsync(
            $"dashboard:line:{startDate?.ToString() ?? "default"}:{endDate?.ToString() ?? "default"}",
            () => GetOrderLineDashboardCoreAsync(startDate, endDate));

    private async Task<OrderLineDashboardDto> GetOrderLineDashboardCoreAsync(DateOnly? startDate = null, DateOnly? endDate = null)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
        var targetStartDate = startDate ?? today;
        var targetEndDate = endDate ?? targetStartDate;
        if (targetEndDate < targetStartDate)
        {
            (targetStartDate, targetEndDate) = (targetEndDate, targetStartDate);
        }

        var overviewSummaries = await GetSummariesWithFallbackAsync(targetStartDate, targetEndDate);
        var shipmentRows = await GetShipmentRowsAsync(targetStartDate, targetEndDate);
        var startUtc = ToBangkokStartUtc(targetStartDate);
        var endUtcExclusive = ToBangkokStartUtc(targetEndDate.AddDays(1));
        var requestedDays = (targetEndDate.DayNumber - targetStartDate.DayNumber) + 1;
        var totalDays = requestedDays <= 0 ? 1 : requestedDays;

        var statusRows = await _context.OrderSummarySnapshots
            .AsNoTracking()
            .Where(x => x.CreatedAt >= startUtc && x.CreatedAt < endUtcExclusive)
            .GroupBy(x => new
            {
                x.DropoffStation,
                x.CurrentStatus
            })
            .Select(g => new OrderLineStatusCountRow(
                g.Key.DropoffStation,
                g.Key.CurrentStatus,
                g.Count()))
            .ToListAsync();

        var lines = statusRows
            .GroupBy(x => NormalizeLineName(x.DropoffStation), StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var statusCounts = group
                    .GroupBy(x => NormalizeStatus(x.CurrentStatus), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(
                        g => g.Key,
                        g => g.Sum(x => x.Count),
                        StringComparer.OrdinalIgnoreCase);
                var totalOrders = statusCounts.Values.Sum();

                return new OrderLineSummaryDto
                {
                    LineName = group.Key,
                    TotalOrders = totalOrders,
                    OrdersPerDay = Math.Round((decimal)totalOrders / totalDays, 1, MidpointRounding.AwayFromZero),
                    StatusBreakdown = BuildStatusBreakdownFromCounts(statusCounts)
                };
            })
            .OrderByDescending(x => x.TotalOrders)
            .ThenBy(x => x.LineName)
            .ToList();

        return new OrderLineDashboardDto
        {
            StartDate = targetStartDate,
            EndDate = targetEndDate,
            TotalOrders = overviewSummaries.Sum(x => x.TotalOrders),
            CompletedOnTime = overviewSummaries.Sum(x => x.CompletedOnTime),
            CompletedLate = overviewSummaries.Sum(x => x.CompletedLate),
            OrdersNotComplete = overviewSummaries.Sum(x => x.OrdersNotComplete),
            AmrOrders = overviewSummaries.Sum(x => x.AmrOrders),
            ManualOrders = overviewSummaries.Sum(x => x.ManualOrders),
            FleetOrders = shipmentRows.Count(x => string.Equals(x.TransportMode, TransportMode.Fleet, StringComparison.OrdinalIgnoreCase)),
            CancelOrders = overviewSummaries.Sum(x => x.CancelCount),
            LineCount = lines.Count,
            Lines = lines
        };
    }

    public Task<OrderLineDailyDashboardDto> GetOrderLineDailyDashboardAsync(string line, DateOnly? startDate = null, DateOnly? endDate = null)
        => GetCachedDashboardAsync(
            $"dashboard:line-daily:{line?.Trim() ?? string.Empty}:{startDate?.ToString() ?? "default"}:{endDate?.ToString() ?? "default"}",
            () => GetOrderLineDailyDashboardCoreAsync(line ?? string.Empty, startDate, endDate));

    private async Task<OrderLineDailyDashboardDto> GetOrderLineDailyDashboardCoreAsync(string line, DateOnly? startDate = null, DateOnly? endDate = null)
    {
        var normalizedLine = NormalizeLineName(line);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
        var targetStartDate = startDate ?? today;
        var targetEndDate = endDate ?? targetStartDate;
        if (targetEndDate < targetStartDate)
        {
            (targetStartDate, targetEndDate) = (targetEndDate, targetStartDate);
        }

        var startUtc = ToBangkokStartUtc(targetStartDate);
        var endUtcExclusive = ToBangkokStartUtc(targetEndDate.AddDays(1));
        var requestedDates = EnumerateDates(targetStartDate, targetEndDate).ToList();
        var completeStatus = OrderStatusMapper.ToDb(OrderStatus.COMPLETE);
        var cancelStatus = OrderStatusMapper.ToDb(OrderStatus.CANCEL);

        var lineQuery = _context.OrderSummarySnapshots
            .AsNoTracking()
            .Where(x => x.CreatedAt >= startUtc &&
                        x.CreatedAt < endUtcExclusive &&
                        (x.DropoffStation == normalizedLine ||
                         x.DropoffStation.Replace("LINE-", string.Empty).Replace("LINE_", string.Empty).Replace("LINE ", string.Empty) == normalizedLine));

        var aggregateCounts = await lineQuery
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalOrders = g.Count(),
                CompletedOnTime = g.Count(x =>
                    x.CurrentStatus == completeStatus &&
                    x.TimeToUse.HasValue &&
                    x.CompleteAt.HasValue &&
                    x.CompleteAt.Value <= x.TimeToUse.Value),
                CompletedLate = g.Count(x =>
                    x.CurrentStatus == completeStatus &&
                    x.TimeToUse.HasValue &&
                    x.CompleteAt.HasValue &&
                    x.CompleteAt.Value > x.TimeToUse.Value),
                OrdersNotComplete = g.Count(x => x.CurrentStatus != completeStatus && x.CurrentStatus != cancelStatus),
                CancelledOrders = g.Count(x => x.CurrentStatus == cancelStatus)
            })
            .SingleOrDefaultAsync();

        var createdAts = await lineQuery
            .Select(x => x.CreatedAt)
            .ToListAsync();

        var lineShipmentRows = await (
                from lot in _context.OrderSubItemPrepareLots.AsNoTracking()
                join subItem in _context.OrderSubItems.AsNoTracking()
                    on lot.OrderSubItemId equals subItem.Id
                join subOrder in _context.OrderSubOrders.AsNoTracking()
                    on subItem.OrderSubOrderId equals subOrder.Id
                join order in lineQuery
                    on subOrder.OrderId equals order.OrderId
                where lot.ShipmentAt.HasValue &&
                      lot.ShipmentAt.Value >= startUtc &&
                      lot.ShipmentAt.Value < endUtcExclusive &&
                      !string.IsNullOrWhiteSpace(lot.ShipmentId)
                select new
                {
                    ShipmentId = lot.ShipmentId!,
                    TransportMode = subOrder.TransportMode
                })
            .ToListAsync();

        var lineShipmentGroups = lineShipmentRows
            .GroupBy(x => x.ShipmentId, StringComparer.OrdinalIgnoreCase)
            .Select(group => new
            {
                TransportMode = group.Select(x => x.TransportMode).FirstOrDefault()
            })
            .ToList();

        var dailyCountsByDate = createdAts
            .GroupBy(ToBangkokDate)
            .ToDictionary(
                g => g.Key,
                g => g.Count());

        return new OrderLineDailyDashboardDto
        {
            LineName = normalizedLine,
            StartDate = targetStartDate,
            EndDate = targetEndDate,
            TotalOrders = aggregateCounts?.TotalOrders ?? 0,
            CompletedOnTime = aggregateCounts?.CompletedOnTime ?? 0,
            CompletedLate = aggregateCounts?.CompletedLate ?? 0,
            OrdersNotComplete = aggregateCounts?.OrdersNotComplete ?? 0,
            FleetOrders = lineShipmentGroups.Count(x => string.Equals(TransportMode.Normalize(x.TransportMode), TransportMode.Fleet, StringComparison.OrdinalIgnoreCase)),
            CancelOrders = aggregateCounts?.CancelledOrders ?? 0,
            DailyOrders = requestedDates
                .Select(date => new OrderLineDailyCountDto
                {
                    Date = date,
                    Count = dailyCountsByDate.TryGetValue(date, out var count) ? count : 0
                })
                .ToList()
        };
    }

    public Task<OrderDepartmentDashboardDto> GetOrderDepartmentDashboardAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        string? departmentName = null)
        => GetCachedDashboardAsync(
            $"dashboard:department:{startDate?.ToString() ?? "default"}:{endDate?.ToString() ?? "default"}:{NormalizeDepartmentName(departmentName)}",
            () => GetOrderDepartmentDashboardCoreAsync(startDate, endDate, departmentName));

    private async Task<OrderDepartmentDashboardDto> GetOrderDepartmentDashboardCoreAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        string? departmentName = null)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
        var targetStartDate = startDate ?? today;
        var targetEndDate = endDate ?? targetStartDate;
        if (targetEndDate < targetStartDate)
        {
            (targetStartDate, targetEndDate) = (targetEndDate, targetStartDate);
        }

        var overviewSummaries = await GetSummariesWithFallbackAsync(targetStartDate, targetEndDate);
        var requestedDepartment = NormalizeDepartmentName(departmentName);

        var startUtc = ToBangkokStartUtc(targetStartDate);
        var endUtcExclusive = ToBangkokStartUtc(targetEndDate.AddDays(1));
        var completeStatus = OrderStatusMapper.ToDb(OrderStatus.COMPLETE);
        var preparingStatus = OrderStatusMapper.ToDb(OrderStatus.PREPARING);
        var cancelStatus = OrderStatusMapper.ToDb(OrderStatus.CANCEL);
        var rejectStatus = OrderStatusMapper.ToDb(OrderStatus.REJECT);

        var userProfiles = await _context.AppUsers
            .AsNoTracking()
            .Include(x => x.Department)
            .Select(x => new DepartmentUserProfileRow(
                x.Id,
                $"user:{x.Id}",
                x.AuthUserKey,
                x.DisplayName,
                x.RoleName,
                x.Department != null ? x.Department.DepartmentName : string.Empty))
            .ToListAsync();

        var profilesByKey = userProfiles
            .Where(x => !string.IsNullOrWhiteSpace(x.AuthUserKey))
            .ToDictionary(x => x.AuthUserKey, x => x, StringComparer.OrdinalIgnoreCase);
        var profilesByDisplayName = userProfiles
            .Where(x => !string.IsNullOrWhiteSpace(x.DisplayName))
            .GroupBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase);

        var aggregates = new Dictionary<string, DepartmentUserAggregate>(StringComparer.OrdinalIgnoreCase);
        foreach (var profile in userProfiles)
        {
            aggregates[profile.GroupKey] = new DepartmentUserAggregate(profile);
        }

        var createdRows = await _context.OrderSummarySnapshots
            .AsNoTracking()
            .Where(x => x.CreatedAt >= startUtc && x.CreatedAt < endUtcExclusive)
            .Select(x => new DepartmentCreatedOrderRow(
                x.OrderId,
                x.CreatedByAuthUserKey,
                x.CreatedByName,
                x.CurrentStatus,
                x.TimeToUse,
                x.CompleteAt))
            .ToListAsync();

        foreach (var row in createdRows)
        {
            var profile = ResolveDepartmentUserProfile(
                row.CreatedByAuthUserKey,
                row.CreatedByName,
                string.Empty,
                string.Empty,
                profilesByKey,
                profilesByDisplayName);
            var aggregate = GetOrCreateDepartmentAggregate(aggregates, profile);

            aggregate.CreatedOrderIds.Add(row.OrderId);

            var normalizedStatus = NormalizeStatus(row.CurrentStatus);
            if (string.Equals(normalizedStatus, completeStatus, StringComparison.OrdinalIgnoreCase) &&
                row.TimeToUse.HasValue &&
                row.CompleteAt.HasValue)
            {
                if (row.CompleteAt.Value <= row.TimeToUse.Value)
                {
                    aggregate.SuccessOrderIds.Add(row.OrderId);
                }
                else
                {
                    aggregate.LateOrderIds.Add(row.OrderId);
                }
            }
            else if (string.Equals(normalizedStatus, cancelStatus, StringComparison.OrdinalIgnoreCase))
            {
                aggregate.CreatedCancelledOrderIds.Add(row.OrderId);
            }
            else if (!string.Equals(normalizedStatus, cancelStatus, StringComparison.OrdinalIgnoreCase) &&
                     !string.Equals(normalizedStatus, rejectStatus, StringComparison.OrdinalIgnoreCase))
            {
                aggregate.NotCompleteOrderIds.Add(row.OrderId);
            }
        }

        var preparingRows = await _context.OrderStepLogs
            .AsNoTracking()
            .Where(x => x.StepAt.HasValue &&
                        x.StepAt >= startUtc &&
                        x.StepAt < endUtcExclusive &&
                        x.StepName == preparingStatus)
            .Select(x => new DepartmentActionOrderRow(
                $"order:{x.OrderId}",
                x.ActionByAuthUserKey,
                x.ActionByName,
                x.ActionByDepartmentName,
                x.ActionByRoleName))
            .ToListAsync();

        var preparingSnapshotRows = await _context.OrderSubOrders
            .AsNoTracking()
            .Where(x =>
                x.PreparingAt.HasValue &&
                x.PreparingAt >= startUtc &&
                x.PreparingAt < endUtcExclusive)
            .Select(x => new DepartmentActionOrderRow(
                $"suborder:{x.Id}",
                x.PreparingByAuthUserKey,
                x.PreparingByName,
                string.Empty,
                string.Empty))
            .ToListAsync();

        foreach (var row in preparingRows.Concat(preparingSnapshotRows)
                     .GroupBy(x => x.ActionKey, StringComparer.OrdinalIgnoreCase)
                     .Select(group => group.First()))
        {
            var profile = ResolveDepartmentUserProfile(
                row.AuthUserKey,
                row.DisplayName,
                row.RoleName,
                row.DepartmentName,
                profilesByKey,
                profilesByDisplayName);
            GetOrCreateDepartmentAggregate(aggregates, profile).PreparedOrderIds.Add(row.ActionKey);
        }

        var cancelLogRows = await _context.OrderStepLogs
            .AsNoTracking()
            .Where(x => x.StepAt.HasValue &&
                        x.StepAt >= startUtc &&
                        x.StepAt < endUtcExclusive &&
                        x.StepName == cancelStatus)
            .Select(x => new DepartmentCancelOrderRow(
                $"order:{x.OrderId}",
                x.ActionByAuthUserKey,
                x.ActionByName,
                x.ActionByDepartmentName,
                x.ActionByRoleName,
                x.StepAt))
            .ToListAsync();

        var cancelSnapshotRows = await _context.OrderSubOrders
            .AsNoTracking()
            .Where(x =>
                x.CancelAt.HasValue &&
                x.CancelAt >= startUtc &&
                x.CancelAt < endUtcExclusive &&
                x.CurrentStatus == cancelStatus)
            .Select(x => new DepartmentCancelOrderRow(
                $"suborder:{x.Id}",
                x.CancelByAuthUserKey ?? string.Empty,
                x.CancelByName ?? string.Empty,
                string.Empty,
                string.Empty,
                x.CancelAt))
            .ToListAsync();

        var cancelRows = cancelLogRows
            .Concat(cancelSnapshotRows)
            .GroupBy(x => x.ActionKey, StringComparer.OrdinalIgnoreCase)
            .Select(group => group
                .OrderByDescending(x => x.StepAt ?? DateTime.MinValue)
                .First())
            .ToList();

        foreach (var row in cancelRows)
        {
            var profile = ResolveDepartmentUserProfile(
                row.AuthUserKey,
                row.DisplayName,
                row.RoleName,
                row.DepartmentName,
                profilesByKey,
                profilesByDisplayName);
            GetOrCreateDepartmentAggregate(aggregates, profile).CancelledOrderIds.Add(row.ActionKey);
        }

        var receiveRows = await (
                from lot in _context.OrderSubItemPrepareLots.AsNoTracking()
                join subItem in _context.OrderSubItems.AsNoTracking()
                    on lot.OrderSubItemId equals subItem.Id
                join subOrder in _context.OrderSubOrders.AsNoTracking()
                    on subItem.OrderSubOrderId equals subOrder.Id
                where lot.ReceivedAt.HasValue &&
                      lot.ReceivedAt.Value >= startUtc &&
                      lot.ReceivedAt.Value < endUtcExclusive
                select new DepartmentReceiveRow(
                    lot.Id,
                    lot.ReceivedByAuthUserKey,
                    lot.ReceivedBy,
                    subOrder.OrderId))
            .ToListAsync();

        foreach (var row in receiveRows)
        {
            var profile = ResolveDepartmentUserProfile(
                row.AuthUserKey,
                row.DisplayName,
                string.Empty,
                string.Empty,
                profilesByKey,
                profilesByDisplayName);
            GetOrCreateDepartmentAggregate(aggregates, profile).ReceivedLotIds.Add(row.LotId);
        }

        var manualShipmentRows = await (
                from lot in _context.OrderSubItemPrepareLots.AsNoTracking()
                join subItem in _context.OrderSubItems.AsNoTracking()
                    on lot.OrderSubItemId equals subItem.Id
                join subOrder in _context.OrderSubOrders.AsNoTracking()
                    on subItem.OrderSubOrderId equals subOrder.Id
                where lot.ShipmentAt.HasValue &&
                      lot.ShipmentAt.Value >= startUtc &&
                      lot.ShipmentAt.Value < endUtcExclusive &&
                      !string.IsNullOrWhiteSpace(lot.ShipmentId) &&
                      subOrder.TransportMode == TransportMode.Manual
                select new DepartmentManualShipmentRow(
                    lot.ShipmentId!,
                    lot.DeliveryBy))
            .ToListAsync();

        foreach (var row in manualShipmentRows
                     .GroupBy(x => x.ShipmentId, StringComparer.OrdinalIgnoreCase)
                     .Select(group => group.First()))
        {
            var profile = ResolveDepartmentUserProfile(
                row.DeliveryBy,
                row.DeliveryBy,
                string.Empty,
                string.Empty,
                profilesByKey,
                profilesByDisplayName);
            GetOrCreateDepartmentAggregate(aggregates, profile).ManualShipmentIds.Add(row.ShipmentId);
        }

        var userAggregates = aggregates.Values.ToList();

        var departments = userAggregates
            .GroupBy(x => NormalizeDepartmentName(x.Profile.DepartmentName), StringComparer.OrdinalIgnoreCase)
            .Select(group => new OrderDepartmentSummaryDto
            {
                DepartmentName = group.Key,
                UserCount = group.Count(),
                CreatedOrders = group.Sum(x => x.CreatedOrderIds.Count),
                CreatedCompletedOnTime = group.Sum(x => x.SuccessOrderIds.Count),
                CreatedCompletedLate = group.Sum(x => x.LateOrderIds.Count),
                CreatedNotComplete = group.Sum(x => x.NotCompleteOrderIds.Count),
                CreatedCancelled = group.Sum(x => x.CreatedCancelledOrderIds.Count),
                TotalOrders = group.Sum(x => x.CreatedOrderIds.Count),
                SuccessOrders = group.Sum(x => x.SuccessOrderIds.Count),
                LateOrders = group.Sum(x => x.LateOrderIds.Count),
                NotCompleteOrders = group.Sum(x => x.NotCompleteOrderIds.Count),
                PreparedOrders = group.Sum(x => x.PreparedOrderIds.Count),
                ManualSentShipments = group.Sum(x => x.ManualShipmentIds.Count),
                CancelledOrders = group.Sum(x => x.CancelledOrderIds.Count),
                ReceivedLots = group.Sum(x => x.ReceivedLotIds.Count),
                Users = group
                    .Select(BuildDepartmentUserDto)
                    .OrderByDescending(x => x.TotalOrders)
                    .ThenBy(x => x.DisplayName)
                    .ToList()
            })
            .OrderByDescending(x => x.TotalOrders)
            .ThenBy(x => x.DepartmentName)
            .ToList();

        if (!string.IsNullOrWhiteSpace(departmentName))
        {
            departments = departments
                .Where(x => string.Equals(x.DepartmentName, requestedDepartment, StringComparison.OrdinalIgnoreCase))
                .ToList();
            userAggregates = userAggregates
                .Where(x => string.Equals(NormalizeDepartmentName(x.Profile.DepartmentName), requestedDepartment, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return new OrderDepartmentDashboardDto
        {
            StartDate = targetStartDate,
            EndDate = targetEndDate,
            TotalOrders = overviewSummaries.Sum(x => x.TotalOrders),
            CompletedOnTime = overviewSummaries.Sum(x => x.CompletedOnTime),
            CompletedLate = overviewSummaries.Sum(x => x.CompletedLate),
            OrdersNotComplete = overviewSummaries.Sum(x => x.OrdersNotComplete),
            AmrOrders = overviewSummaries.Sum(x => x.AmrOrders),
            ManualOrders = overviewSummaries.Sum(x => x.ManualOrders),
            FleetOrders = (await GetShipmentRowsAsync(targetStartDate, targetEndDate)).Count(x => string.Equals(x.TransportMode, TransportMode.Fleet, StringComparison.OrdinalIgnoreCase)),
            CancelOrders = overviewSummaries.Sum(x => x.CancelCount),
            Departments = departments
        };
    }

    private async Task<OrderOverviewDashboardDto> GetOrderOverviewCoreAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        bool includeDailySummaries)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone));
        var targetStartDate = startDate ?? today;
        var targetEndDate = endDate ?? targetStartDate;
        if (targetEndDate < targetStartDate)
        {
            (targetStartDate, targetEndDate) = (targetEndDate, targetStartDate);
        }

        var summaries = await GetSummariesWithFallbackAsync(targetStartDate, targetEndDate);
        var shipmentRows = await GetShipmentRowsAsync(targetStartDate, targetEndDate);

        var totalOrders = summaries.Sum(x => x.TotalOrders);
        var completedOnTime = summaries.Sum(x => x.CompletedOnTime);
        var completedLate = summaries.Sum(x => x.CompletedLate);
        var ordersNotComplete = summaries.Sum(x => x.OrdersNotComplete);
        var totalDeliveryRounds = summaries.Sum(x => x.TotalDeliveryRounds);
        var amrShipments = summaries.Sum(x => x.AmrOrders);
        var manualShipments = summaries.Sum(x => x.ManualOrders);
        var fleetOrders = shipmentRows.Count(x => string.Equals(x.TransportMode, TransportMode.Fleet, StringComparison.OrdinalIgnoreCase));
        var cancelOrders = summaries.Sum(x => x.CancelCount);

        var statusBreakdown = BuildStatusBreakdown(summaries);

        var dailyTrend = summaries
            .OrderBy(x => x.SummaryDate)
            .Select(x => new OrderOverviewDailyTrendDto
            {
                Date = x.SummaryDate,
                TotalOrders = x.TotalOrders,
                CompletedOnTime = x.CompletedOnTime,
                CompletedLate = x.CompletedLate,
                OrdersNotComplete = x.OrdersNotComplete,
                CancelOrders = x.CancelCount
            })
            .ToList();

        var dailySummaries = includeDailySummaries
            ? BuildDailySummaries(summaries)
            : [];

        return new OrderOverviewDashboardDto
        {
            StartDate = targetStartDate,
            EndDate = targetEndDate,
            TotalOrders = totalOrders,
            CompletedOnTime = completedOnTime,
            CompletedLate = completedLate,
            OrdersNotComplete = ordersNotComplete,
            AmrOrders = amrShipments,
            ManualOrders = manualShipments,
            FleetOrders = fleetOrders,
            CancelOrders = cancelOrders,
            StatusBreakdown = statusBreakdown,
            DeliverySplit =
            [
                new OrderOverviewDeliverySystemCountDto { DeliverySystem = "totalDeliveryRounds", Count = totalDeliveryRounds },
                new OrderOverviewDeliverySystemCountDto { DeliverySystem = "AMR", Count = amrShipments },
                new OrderOverviewDeliverySystemCountDto { DeliverySystem = "Manual", Count = manualShipments },
                new OrderOverviewDeliverySystemCountDto { DeliverySystem = "Fleet", Count = fleetOrders }
            ],
            DailyTrend = dailyTrend,
            DailySummaries = dailySummaries
        };
    }

    private async Task<List<OrderDailyOverviewSummary>> GetSummariesWithFallbackAsync(
        DateOnly startDate,
        DateOnly endDate)
    {
        var requestedDates = EnumerateDates(startDate, endDate).ToList();
        if (requestedDates.Count == 0)
        {
            return [];
        }

        var summaries = await _context.OrderDailyOverviewSummaries
            .AsNoTracking()
            .Where(x => x.SummaryDate >= startDate && x.SummaryDate <= endDate)
            .ToListAsync();

        var existingDates = summaries
            .Select(x => x.SummaryDate)
            .ToHashSet();
        var missingDates = requestedDates
            .Where(x => !existingDates.Contains(x))
            .ToList();
        var refreshCutoff = DateTime.UtcNow - DashboardCacheDuration;
        var staleExists = summaries.Any(x => x.UpdatedAt < refreshCutoff);

        if (missingDates.Count > 0 || staleExists)
        {
            var datesToRefresh = missingDates.Count > 0
                ? requestedDates
                : requestedDates;
            await _orderDailyOverviewRefreshService.RefreshDatesAsync(datesToRefresh);
            summaries = await _context.OrderDailyOverviewSummaries
                .AsNoTracking()
                .Where(x => x.SummaryDate >= startDate && x.SummaryDate <= endDate)
                .ToListAsync();
        }

        var summaryByDate = summaries.ToDictionary(x => x.SummaryDate);
        return requestedDates
            .Select(date => summaryByDate.TryGetValue(date, out var summary)
                ? summary
                : new OrderDailyOverviewSummary { SummaryDate = date })
            .ToList();
    }

    private static IEnumerable<DateOnly> EnumerateDates(DateOnly startDate, DateOnly endDate)
    {
        for (var date = startDate; date <= endDate; date = date.AddDays(1))
        {
            yield return date;
        }
    }

    private static List<OrderOverviewDailySummaryDto> BuildDailySummaries(
        IEnumerable<OrderDailyOverviewSummary> summaries)
    {
        return summaries
            .OrderByDescending(x => x.SummaryDate)
            .Select(x => new OrderOverviewDailySummaryDto
            {
                Date = x.SummaryDate,
                TotalOrders = x.TotalOrders,
                CompletedOnTime = x.CompletedOnTime,
                CompletedLate = x.CompletedLate,
                OrdersNotComplete = x.OrdersNotComplete,
                StatusBreakdown = BuildStatusBreakdown(x)
            })
            .ToList();
    }

    private static List<OrderOverviewStatusCountDto> BuildStatusBreakdown(IEnumerable<OrderDailyOverviewSummary> summaries)
    {
        var list = summaries.ToList();
        return
        [
            new OrderOverviewStatusCountDto { Status = OrderStatusMapper.ToDb(OrderStatus.PENDING), Count = list.Sum(x => x.OrderPlacedCount) },
            new OrderOverviewStatusCountDto { Status = OrderStatusMapper.ToDb(OrderStatus.SHIPMENT), Count = list.Sum(x => x.ShipmentCount) },
            new OrderOverviewStatusCountDto { Status = OrderStatusMapper.ToDb(OrderStatus.SHIPMENT_PARTIAL), Count = list.Sum(x => x.ShipmentPartialCount) },
            new OrderOverviewStatusCountDto { Status = OrderStatusMapper.ToDb(OrderStatus.COMPLETE), Count = list.Sum(x => x.CompleteCount) },
            new OrderOverviewStatusCountDto { Status = OrderStatusMapper.ToDb(OrderStatus.CANCEL), Count = list.Sum(x => x.CancelCount) }
        ];
    }

    private static List<OrderOverviewStatusCountDto> BuildStatusBreakdown(OrderDailyOverviewSummary summary)
    {
        return BuildStatusBreakdown(new[] { summary });
    }

    private static List<OrderOverviewStatusCountDto> BuildStatusBreakdownFromCounts(
        IReadOnlyDictionary<string, int> statusCounts)
    {
        return
        [
            BuildStatusCount(OrderStatus.PENDING, statusCounts),
            BuildStatusCount(OrderStatus.SHIPMENT, statusCounts),
            BuildStatusCount(OrderStatus.SHIPMENT_PARTIAL, statusCounts),
            BuildStatusCount(OrderStatus.COMPLETE, statusCounts),
            BuildStatusCount(OrderStatus.CANCEL, statusCounts)
        ];
    }

    private static OrderOverviewStatusCountDto BuildStatusCount(
        OrderStatus status,
        IReadOnlyDictionary<string, int> statusCounts)
    {
        var dbStatus = OrderStatusMapper.ToDb(status);
        return new OrderOverviewStatusCountDto
        {
            Status = dbStatus,
            Count = statusCounts.TryGetValue(dbStatus, out var count) ? count : 0
        };
    }

    private static int? WeightedAverageDuration(IEnumerable<UserWorkDailySummary> rows)
    {
        var weightedRows = rows
            .Where(x => x.AvgDurationSeconds.HasValue && x.TotalCount > 0)
            .Select(x => new
            {
                Duration = x.AvgDurationSeconds!.Value,
                x.TotalCount
            })
            .ToList();

        var totalCount = weightedRows.Sum(x => x.TotalCount);
        if (totalCount <= 0)
        {
            return null;
        }

        return (int)Math.Round(weightedRows.Sum(x => x.Duration * x.TotalCount) / (decimal)totalCount);
    }

    private async Task<List<OrderCancelOrderDetailDto>> GetCancelOrderDetailsAsync(DateOnly startDate, DateOnly endDate)
    {
        var canceledOrders = await GetCancelDashboardRowsAsync(startDate, endDate);

        if (canceledOrders.Count == 0)
        {
            return [];
        }

        var cancelRowsByOrderId = canceledOrders
            .GroupBy(x => x.OrderId)
            .ToDictionary(
                x => x.Key,
                x => x.OrderByDescending(row => row.CancelAt).First());

        var orderIds = cancelRowsByOrderId.Keys.ToList();
        var orderNosByOrderId = await _context.OrderSummarySnapshots
            .AsNoTracking()
            .Where(x => orderIds.Contains(x.OrderId))
            .Select(x => new { x.OrderId, x.OrderNo })
            .ToDictionaryAsync(x => x.OrderId, x => x.OrderNo);

        return cancelRowsByOrderId
            .Values
            .OrderByDescending(x => x.CancelAt)
            .ThenBy(x => x.OrderId)
            .Select(x => new OrderCancelOrderDetailDto
            {
                OrderId = x.OrderId,
                OrderNo = orderNosByOrderId.TryGetValue(x.OrderId, out var orderNo) ? orderNo : x.OrderId.ToString(),
                Reason = string.IsNullOrWhiteSpace(x.CancelReason) ? string.Empty : x.CancelReason.Trim(),
                CancelBy = string.IsNullOrWhiteSpace(x.CancelByName) ? string.Empty : x.CancelByName.Trim(),
                CancelAt = x.CancelAt
            })
            .ToList();
    }

    private async Task<List<OrderCancelDailyCountDto>> GetCancelOrderCountsByDateAsync(DateOnly startDate, DateOnly endDate)
    {
        var requestedDates = EnumerateDates(startDate, endDate).ToList();
        if (requestedDates.Count == 0)
        {
            return [];
        }

        var canceledOrders = await GetCancelDashboardRowsAsync(startDate, endDate);

        var countsByDate = canceledOrders
            .GroupBy(x => ToBangkokDate(x.CancelAt))
            .ToDictionary(g => g.Key, g => g.Select(x => x.OrderId).Distinct().Count());

        return requestedDates
            .Select(date => new OrderCancelDailyCountDto
            {
                Date = date,
                Count = countsByDate.TryGetValue(date, out var count) ? count : 0
            })
            .ToList();
    }

    private async Task<List<CancelDashboardRow>> GetCancelDashboardRowsAsync(DateOnly startDate, DateOnly endDate)
    {
        var startUtc = ToBangkokStartUtc(startDate);
        var endUtcExclusive = ToBangkokStartUtc(endDate.AddDays(1));
        var cancelOrderStatus = OrderStatusMapper.ToDb(OrderStatus.CANCEL);

        var cancelLogRows = await _context.OrderStepLogs
            .AsNoTracking()
            .Where(x => x.StepAt.HasValue &&
                        x.StepAt >= startUtc &&
                        x.StepAt < endUtcExclusive &&
                        x.StepName == cancelOrderStatus)
            .Select(x => new CancelDashboardRow(
                x.OrderId,
                x.ActionByName,
                x.CancelReason,
                x.StepAt!.Value))
            .ToListAsync();

        var cancelSnapshotRows = await _context.OrderSubOrders
            .AsNoTracking()
            .Where(x =>
                x.CancelAt.HasValue &&
                x.CancelAt >= startUtc &&
                x.CancelAt < endUtcExclusive &&
                x.CurrentStatus == cancelOrderStatus)
            .Select(x => new CancelDashboardRow(
                x.OrderId,
                x.CancelByName,
                x.CancelReason ?? string.Empty,
                x.CancelAt!.Value))
            .ToListAsync();

        return cancelLogRows
            .Concat(cancelSnapshotRows)
            .GroupBy(x => new
            {
                x.OrderId,
                x.CancelAt
            })
            .Select(group => group.First())
            .ToList();
    }

    private async Task<List<ShipmentRow>> GetShipmentRowsAsync(
        DateOnly startDate,
        DateOnly endDate,
        string? transportMode = null)
    {
        var startUtc = ToBangkokStartUtc(startDate);
        var endUtcExclusive = ToBangkokStartUtc(endDate.AddDays(1));
        var normalizedTransportMode = NormalizeTransportModeFilter(transportMode);

        var shipmentRowsRaw = await (
                from lot in _context.OrderSubItemPrepareLots.AsNoTracking()
                join subItem in _context.OrderSubItems.AsNoTracking()
                    on lot.OrderSubItemId equals subItem.Id
                join subOrder in _context.OrderSubOrders.AsNoTracking()
                    on subItem.OrderSubOrderId equals subOrder.Id
                where lot.ShipmentId != null && lot.ShipmentId != string.Empty
                select new
                {
                    ShipmentId = lot.ShipmentId!,
                    EffectiveAt = lot.ShipmentAt ?? lot.CreatedAt,
                    TransportMode = subOrder.TransportMode,
                    DeliveryBy = lot.DeliveryBy
                })
            .Where(x => x.EffectiveAt >= startUtc && x.EffectiveAt < endUtcExclusive)
            .ToListAsync();

        var shipmentRows = shipmentRowsRaw
            .Select(x => new ShipmentRow(
                x.ShipmentId,
                x.EffectiveAt,
                TransportMode.Normalize(x.TransportMode),
                string.IsNullOrWhiteSpace(x.DeliveryBy) ? string.Empty : x.DeliveryBy.Trim()))
            .ToList();

        if (!string.IsNullOrWhiteSpace(normalizedTransportMode))
        {
            shipmentRows = shipmentRows
                .Where(x => string.Equals(x.TransportMode, normalizedTransportMode, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        return shipmentRows
            .GroupBy(x => x.ShipmentId, StringComparer.OrdinalIgnoreCase)
            .Select(group => new ShipmentRow(
                group.Key,
                group.Min(x => x.EffectiveAt),
                group.Select(x => x.TransportMode).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? string.Empty,
                group.Select(x => x.DeliveryBy).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? string.Empty))
            .ToList();
    }

    private static List<OrderShipmentDailySummaryDto> BuildShipmentDailySummaries(
        DateOnly startDate,
        DateOnly endDate,
        IReadOnlyCollection<ShipmentRow> shipmentRows)
    {
        var requestedDates = EnumerateDates(startDate, endDate).ToList();
        if (requestedDates.Count == 0)
        {
            return [];
        }

        var groupedByDate = shipmentRows
            .GroupBy(x => ToBangkokDate(x.EffectiveAt))
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var shipments = g.ToList();
                    return new OrderShipmentDailySummaryDto
                    {
                        Date = g.Key,
                        TotalShipments = shipments.Count,
                        AmrShipments = shipments.Count(x => string.Equals(x.TransportMode, TransportMode.Amr, StringComparison.OrdinalIgnoreCase)),
                        ManualShipments = shipments.Count(x => string.Equals(x.TransportMode, TransportMode.Manual, StringComparison.OrdinalIgnoreCase)),
                        FleetShipments = shipments.Count(x => string.Equals(x.TransportMode, TransportMode.Fleet, StringComparison.OrdinalIgnoreCase))
                    };
                });

        return requestedDates
            .Select(date => groupedByDate.TryGetValue(date, out var summary)
                ? summary
                : new OrderShipmentDailySummaryDto { Date = date })
            .ToList();
    }

    private static List<OrderShipmentTransportModeDailySummaryDto> BuildShipmentTransportModeSummaries(
        DateOnly startDate,
        DateOnly endDate,
        IReadOnlyCollection<ShipmentRow> shipmentRows)
    {
        var requestedDates = EnumerateDates(startDate, endDate).ToList();
        if (requestedDates.Count == 0)
        {
            return [];
        }

        var groupedByDate = shipmentRows
            .GroupBy(x => ToBangkokDate(x.EffectiveAt))
            .ToDictionary(
                g => g.Key,
                g => new OrderShipmentTransportModeDailySummaryDto
                {
                    Date = g.Key,
                    TotalShipments = g.Count(),
                    TransportModes = g
                        .GroupBy(x => string.IsNullOrWhiteSpace(x.TransportMode) ? "UNKNOWN" : x.TransportMode, StringComparer.OrdinalIgnoreCase)
                        .Select(modeGroup => new OrderShipmentTransportModeCountDto
                        {
                            TransportMode = modeGroup.Key,
                            TotalShipments = modeGroup.Count(),
                            DeliveryByBreakdown = modeGroup
                                .GroupBy(x => string.IsNullOrWhiteSpace(x.DeliveryBy) ? "UNKNOWN" : x.DeliveryBy, StringComparer.OrdinalIgnoreCase)
                                .Select(deliveryGroup => new OrderShipmentTransportModeDeliveryByCountDto
                                {
                                    DeliveryBy = deliveryGroup.Key,
                                    TotalShipments = deliveryGroup.Count()
                                })
                                .OrderByDescending(x => x.TotalShipments)
                                .ThenBy(x => x.DeliveryBy, StringComparer.OrdinalIgnoreCase)
                                .ToList()
                        })
                        .OrderByDescending(x => x.TotalShipments)
                        .ThenBy(x => x.TransportMode, StringComparer.OrdinalIgnoreCase)
                        .ToList()
                });

        return requestedDates
            .Select(date => groupedByDate.TryGetValue(date, out var summary)
                ? summary
                : new OrderShipmentTransportModeDailySummaryDto { Date = date })
            .ToList();
    }

    private static string? NormalizeTransportModeFilter(string? transportMode)
    {
        var normalized = TransportMode.Normalize(transportMode);
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    private async Task<T> GetCachedDashboardAsync<T>(string cacheKey, Func<Task<T>> factory)
    {
        if (_cache.TryGetValue(cacheKey, out T? cached) && cached != null)
        {
            return cached;
        }

        var value = await factory();
        _cache.Set(
            cacheKey,
            value,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = DashboardCacheDuration
            });
        return value;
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

    private static DateTime ToBangkokStartUtc(DateOnly date)
    {
        var localDateTime = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(localDateTime, BangkokTimeZone);
    }

    private static DateOnly ToBangkokDate(DateTime utcDateTime)
    {
        var utc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, BangkokTimeZone));
    }

    private static string NormalizeLineName(string? lineName)
    {
        return LineNameNormalizer.NormalizeDisplayName(lineName);
    }

    private static string NormalizeStatus(string? status)
    {
        return string.IsNullOrWhiteSpace(status) ? string.Empty : status.Trim();
    }

    private static string NormalizeUserKey(string? userKey)
    {
        return string.IsNullOrWhiteSpace(userKey) ? string.Empty : userKey.Trim();
    }

    private static string NormalizeDepartmentName(string? departmentName)
    {
        var value = (departmentName ?? string.Empty).Trim();
        if (value.Length == 0)
        {
            return "Other";
        }

        if (string.Equals(value, "Busrun", StringComparison.OrdinalIgnoreCase))
        {
            return "Busrun";
        }

        if (string.Equals(value, "Warehouse", StringComparison.OrdinalIgnoreCase))
        {
            return "Warehouse";
        }

        if (string.Equals(value, "SMT", StringComparison.OrdinalIgnoreCase))
        {
            return "SMT";
        }

        if (string.Equals(value, "PTM", StringComparison.OrdinalIgnoreCase))
        {
            return "PTM";
        }

        if (string.Equals(value, "Production", StringComparison.OrdinalIgnoreCase))
        {
            return "Production";
        }

        if (string.Equals(value, "WIP", StringComparison.OrdinalIgnoreCase))
        {
            return "WIP";
        }

        if (string.Equals(value, "Other", StringComparison.OrdinalIgnoreCase))
        {
            return "Other";
        }

        return "Other";
    }

    private static DepartmentUserProfileRow ResolveDepartmentUserProfile(
        string? authUserKey,
        string? displayName,
        string? roleName,
        string? departmentName,
        IReadOnlyDictionary<string, DepartmentUserProfileRow> profilesByKey,
        IReadOnlyDictionary<string, DepartmentUserProfileRow> profilesByDisplayName)
    {
        var normalizedKey = NormalizeUserKey(authUserKey);
        if (!string.IsNullOrWhiteSpace(normalizedKey) &&
            profilesByKey.TryGetValue(normalizedKey, out var matchedByKey))
        {
            return matchedByKey;
        }

        var normalizedDisplayName = (displayName ?? string.Empty).Trim();
        if (!string.IsNullOrWhiteSpace(normalizedDisplayName) &&
            profilesByDisplayName.TryGetValue(normalizedDisplayName, out var matchedByDisplayName))
        {
            return matchedByDisplayName;
        }

        var fallbackDisplayName = !string.IsNullOrWhiteSpace(normalizedDisplayName)
            ? normalizedDisplayName
            : !string.IsNullOrWhiteSpace(normalizedKey)
                ? normalizedKey
                : "Unknown";

        var groupKey = !string.IsNullOrWhiteSpace(normalizedKey)
            ? normalizedKey
            : $"name:{fallbackDisplayName}";

        return new DepartmentUserProfileRow(
            null,
            groupKey,
            normalizedKey,
            fallbackDisplayName,
            (roleName ?? string.Empty).Trim(),
            NormalizeDepartmentName(departmentName));
    }

    private static DepartmentUserAggregate GetOrCreateDepartmentAggregate(
        IDictionary<string, DepartmentUserAggregate> aggregates,
        DepartmentUserProfileRow profile)
    {
        if (!aggregates.TryGetValue(profile.GroupKey, out var aggregate))
        {
            aggregate = new DepartmentUserAggregate(profile);
            aggregates[profile.GroupKey] = aggregate;
        }

        return aggregate;
    }

    private static OrderDepartmentUserDto BuildDepartmentUserDto(DepartmentUserAggregate aggregate)
    {
        return new OrderDepartmentUserDto
        {
            UserId = aggregate.Profile.UserId,
            DisplayName = aggregate.Profile.DisplayName,
            CreatedOrders = aggregate.CreatedOrderIds.Count,
            CreatedCompletedOnTime = aggregate.SuccessOrderIds.Count,
            CreatedCompletedLate = aggregate.LateOrderIds.Count,
            CreatedNotComplete = aggregate.NotCompleteOrderIds.Count,
            CreatedCancelled = aggregate.CreatedCancelledOrderIds.Count,
            TotalOrders = aggregate.CreatedOrderIds.Count,
            SuccessOrders = aggregate.SuccessOrderIds.Count,
            LateOrders = aggregate.LateOrderIds.Count,
            NotCompleteOrders = aggregate.NotCompleteOrderIds.Count,
            PreparedOrders = aggregate.PreparedOrderIds.Count,
            ManualSentShipments = aggregate.ManualShipmentIds.Count,
            CancelledOrders = aggregate.CancelledOrderIds.Count,
            ReceivedLots = aggregate.ReceivedLotIds.Count
        };
    }

    private static UserActivityTodayUserDto BuildUserActivityTodayDto(UserActivityAggregate aggregate)
    {
        return new UserActivityTodayUserDto
        {
            UserId = aggregate.Profile.UserId,
            AuthUserKey = aggregate.Profile.AuthUserKey,
            DisplayName = aggregate.Profile.DisplayName,
            RoleName = aggregate.Profile.RoleName,
            DepartmentName = aggregate.Profile.DepartmentName,
            OrderCount = aggregate.TouchedOrderIds.Count,
            ActionCount = aggregate.ActionCount,
            CreatedOrders = aggregate.CreatedOrderIds.Count,
            SuccessOrders = aggregate.SuccessOrderIds.Count,
            LateOrders = aggregate.LateOrderIds.Count,
            NotCompleteOrders = aggregate.NotCompleteOrderIds.Count,
            PreparedOrders = aggregate.PreparedOrderIds.Count,
            CancelledOrders = aggregate.CancelledOrderIds.Count,
            ReceivedLots = aggregate.ReceivedLotIds.Count,
            ManualSentShipments = aggregate.ManualShipmentIds.Count,
            FirstActionAt = aggregate.FirstActionAt,
            LastActionAt = aggregate.LastActionAt,
            Actions = BuildUserActivityActionBreakdown(aggregate)
        };
    }

    private static List<UserActivityActionCountDto> BuildUserActivityActionBreakdown(UserActivityAggregate aggregate)
    {
        return new List<UserActivityActionCountDto>
        {
            new UserActivityActionCountDto
            {
                Action = "Created",
                ActionStatus = OrderStatusMapper.ToDb(OrderStatus.ORDER_PLACED),
                Count = aggregate.CreatedOrderIds.Count
            },
            new UserActivityActionCountDto
            {
                Action = "Prepared",
                ActionStatus = OrderStatusMapper.ToDb(OrderStatus.PREPARING),
                Count = aggregate.PreparedOrderIds.Count
            },
            new UserActivityActionCountDto
            {
                Action = "Completed",
                ActionStatus = OrderStatusMapper.ToDb(OrderStatus.COMPLETE),
                Count = aggregate.CompletedOrderIds.Count
            },
            new UserActivityActionCountDto
            {
                Action = "Cancelled",
                ActionStatus = OrderStatusMapper.ToDb(OrderStatus.CANCEL),
                Count = aggregate.CancelledOrderIds.Count
            },
            new UserActivityActionCountDto
            {
                Action = "Received",
                ActionStatus = "RECEIVE",
                Count = aggregate.ReceivedLotIds.Count
            },
            new UserActivityActionCountDto
            {
                Action = "Manual shipment",
                ActionStatus = "MANUAL",
                Count = aggregate.ManualShipmentIds.Count
            }
        }
        .Where(x => x.Count > 0)
        .ToList();
    }

    private static UserActivityAggregate GetOrCreateUserActivityAggregate(
        IDictionary<string, UserActivityAggregate> aggregates,
        DepartmentUserProfileRow profile)
    {
        if (!aggregates.TryGetValue(profile.GroupKey, out var aggregate))
        {
            aggregate = new UserActivityAggregate(profile);
            aggregates[profile.GroupKey] = aggregate;
        }
        return aggregate;
    }

    private sealed record OrderLineStatusCountRow(string DropoffStation, string CurrentStatus, int Count);
    private sealed record UserActivityLatestRow(string UserGroupKey, string AuthUserKey, string DisplayName, string RoleName, string DepartmentName);
    private sealed record UserActivityActionRow(string UserGroupKey, string Action, string ActionStatus, int Count);
    private sealed record UserActivityCreatedOrderRow(int OrderId, string CreatedByAuthUserKey, string CreatedByName, string CurrentStatus, DateTime CreatedAt, DateTime? TimeToUse, DateTime? CompleteAt);
    private sealed record UserActivityStepRow(int OrderId, int? SubOrderId, string? SubOrderNo, string StepName, string ActionStatus, DateTime StepAt, string AuthUserKey, string DisplayName, string RoleName, string DepartmentName);
    private sealed record UserActivityCancelRow(string ActionKey, int OrderId, string AuthUserKey, string DisplayName, string RoleName, string DepartmentName, DateTime StepAt);
    private sealed record UserActivityReceiveRow(int LotId, string? AuthUserKey, string? DisplayName, DateTime ReceivedAt, int OrderId);
    private sealed record UserActivityManualShipmentRow(string ShipmentId, string? DeliveryBy, DateTime ShipmentAt, int OrderId);
    private sealed record CancelDashboardRow(int OrderId, string? CancelByName, string? CancelReason, DateTime CancelAt);
    private sealed record ShipmentRow(string ShipmentId, DateTime EffectiveAt, string TransportMode, string DeliveryBy);
    private sealed record DepartmentUserProfileRow(int? UserId, string GroupKey, string AuthUserKey, string DisplayName, string RoleName, string DepartmentName);
    private sealed record DepartmentCreatedOrderRow(int OrderId, string CreatedByAuthUserKey, string CreatedByName, string CurrentStatus, DateTime? TimeToUse, DateTime? CompleteAt);
    private sealed record DepartmentActionOrderRow(string ActionKey, string AuthUserKey, string DisplayName, string DepartmentName, string RoleName);
    private sealed record DepartmentCancelOrderRow(string ActionKey, string AuthUserKey, string DisplayName, string DepartmentName, string RoleName, DateTime? StepAt);
    private sealed record DepartmentReceiveRow(int LotId, string? AuthUserKey, string? DisplayName, int OrderId);
    private sealed record DepartmentManualShipmentRow(string ShipmentId, string? DeliveryBy);

    private sealed class DepartmentUserAggregate
    {
        public DepartmentUserAggregate(DepartmentUserProfileRow profile)
        {
            Profile = profile;
        }

        public DepartmentUserProfileRow Profile { get; }
        public HashSet<int> CreatedOrderIds { get; } = new();
        public HashSet<int> SuccessOrderIds { get; } = new();
        public HashSet<int> LateOrderIds { get; } = new();
        public HashSet<int> NotCompleteOrderIds { get; } = new();
        public HashSet<int> CreatedCancelledOrderIds { get; } = new();
        public HashSet<string> PreparedOrderIds { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> ManualShipmentIds { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> CancelledOrderIds { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<int> ReceivedLotIds { get; } = new();
    }

    private sealed class UserActivityAggregate
    {
        public UserActivityAggregate(DepartmentUserProfileRow profile)
        {
            Profile = profile;
        }

        public DepartmentUserProfileRow Profile { get; }

        public HashSet<int> CreatedOrderIds { get; } = new();
        public HashSet<int> SuccessOrderIds { get; } = new();
        public HashSet<int> LateOrderIds { get; } = new();
        public HashSet<int> NotCompleteOrderIds { get; } = new();
        public HashSet<int> PreparedOrderIds { get; } = new();
        public HashSet<int> CancelledOrderIds { get; } = new();
        public HashSet<int> ReceivedLotIds { get; } = new();
        public HashSet<string> ManualShipmentIds { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<int> CompletedOrderIds { get; } = new();
        public HashSet<int> RejectedOrderIds { get; } = new();
        public HashSet<int> ShippedOrderIds { get; } = new();
        public HashSet<int> TouchedOrderIds { get; } = new();
        public List<DateTime> EventTimes { get; } = new List<DateTime>();

        public int ActionCount =>
            CreatedOrderIds.Count +
            PreparedOrderIds.Count +
            CompletedOrderIds.Count +
            CancelledOrderIds.Count +
            ReceivedLotIds.Count +
            ManualShipmentIds.Count;

        public DateTime? FirstActionAt => EventTimes.Count == 0 ? null : EventTimes.Min();
        public DateTime? LastActionAt => EventTimes.Count == 0 ? null : EventTimes.Max();
    }
}
