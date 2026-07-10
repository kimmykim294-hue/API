using Microsoft.EntityFrameworkCore;
using OrderApi.Authorization;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class UserWorkDashboardRefreshService : IUserWorkDashboardRefreshService
{
    private static readonly TimeZoneInfo BangkokTimeZone = ResolveBangkokTimeZone();
    private readonly AppDbContext _context;

    public UserWorkDashboardRefreshService(AppDbContext context)
    {
        _context = context;
    }

    public async Task RefreshDatesAsync(IEnumerable<DateOnly> summaryDates, CancellationToken cancellationToken = default)
    {
        var dates = summaryDates
            .Distinct()
            .OrderBy(x => x)
            .ToList();

        if (dates.Count == 0)
        {
            return;
        }

        foreach (var date in dates)
        {
            await RefreshDateAsync(date, cancellationToken);
        }
    }

    private async Task RefreshDateAsync(DateOnly summaryDate, CancellationToken cancellationToken)
    {
        var startUtc = ToBangkokStartUtc(summaryDate);
        var endUtc = ToBangkokStartUtc(summaryDate.AddDays(1));
        var profiles = await LoadProfilesAsync(cancellationToken);
        var segments = new List<OrderWorkSegment>();

        await AddProductionOrderSegmentsAsync(segments, profiles, summaryDate, startUtc, endUtc, cancellationToken);
        await AddSubOrderWorkflowSegmentsAsync(segments, profiles, summaryDate, startUtc, endUtc, cancellationToken);
        await AddManualDeliverySegmentsAsync(segments, profiles, summaryDate, startUtc, endUtc, cancellationToken);

        await _context.OrderWorkSegments
            .Where(x => x.SegmentDate == summaryDate)
            .ExecuteDeleteAsync(cancellationToken);
        await _context.UserWorkDailySummaries
            .Where(x => x.SummaryDate == summaryDate)
            .ExecuteDeleteAsync(cancellationToken);

        if (segments.Count > 0)
        {
            _context.OrderWorkSegments.AddRange(segments);
            _context.UserWorkDailySummaries.AddRange(BuildSummaries(summaryDate, segments));
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task AddProductionOrderSegmentsAsync(
        ICollection<OrderWorkSegment> segments,
        ProfileLookup profiles,
        DateOnly summaryDate,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        var cancelStatus = OrderStatusMapper.ToDb(OrderStatus.CANCEL);

        var orders = await _context.OrderSummarySnapshots
            .AsNoTracking()
            .Where(x =>
                (x.CreatedAt >= startUtc && x.CreatedAt < endUtc) ||
                (x.CancelAt.HasValue && x.CancelAt >= startUtc && x.CancelAt < endUtc) ||
                (x.CompleteAt.HasValue && x.CompleteAt >= startUtc && x.CompleteAt < endUtc))
            .Select(x => new ProductionOrderRow(
                x.OrderId,
            x.CurrentStatus,
            x.CreatedAt,
            x.CreatedByAuthUserKey,
            x.CreatedByName,
            x.CancelAt,
            x.CancelByName,
            x.CompleteAt,
            x.CompleteByAuthUserKey,
            x.CompleteByName,
            x.TimeToUse))
            .ToListAsync(cancellationToken);

        foreach (var order in orders)
        {
            if (order.CreatedAt >= startUtc && order.CreatedAt < endUtc)
            {
                AddPointSegment(segments, summaryDate, UserWorkRoleGroup.Production, UserWorkMetricType.CreateOrder, order.OrderId, null, null, ResolveProfile(profiles, order.CreatedByAuthUserKey, order.CreatedByName), order.CreatedAt, order.TimeToUse);
            }

            if (order.CancelAt.HasValue && order.CancelAt.Value >= startUtc && order.CancelAt.Value < endUtc)
            {
                var actor = ResolveProfile(profiles, string.Empty, order.CancelByName, UserWorkRoleGroup.System);
                var roleGroup = string.Equals(actor.DisplayName, "SYSTEM", StringComparison.OrdinalIgnoreCase)
                    ? UserWorkRoleGroup.System
                    : UserWorkRoleGroup.Production;
                AddPointSegment(segments, summaryDate, roleGroup, UserWorkMetricType.CancelOrder, order.OrderId, null, null, actor, order.CancelAt.Value, order.TimeToUse);
            }

            if (order.CompleteAt.HasValue && order.CompleteAt.Value >= startUtc && order.CompleteAt.Value < endUtc)
            {
                AddPointSegment(segments, summaryDate, UserWorkRoleGroup.Production, UserWorkMetricType.CompleteOrder, order.OrderId, null, null, ResolveProfile(profiles, order.CompleteByAuthUserKey, order.CompleteByName), order.CompleteAt.Value, order.TimeToUse);
            }
        }

        var arrivedRows = await _context.OrderSubOrders
            .AsNoTracking()
            .Where(x =>
                x.ArriveAt.HasValue &&
                x.ArriveAt >= startUtc &&
                x.ArriveAt < endUtc &&
                x.Order != null &&
                x.Order.SummarySnapshot != null &&
                x.Order.SummarySnapshot.CompleteAt == null &&
                x.Order.SummarySnapshot.CurrentStatus != cancelStatus)
            .Select(x => new ProductionArriveRow(
                x.OrderId,
                x.Id,
                x.ArriveAt!.Value,
                x.Order!.SummarySnapshot!.TimeToUse,
                x.Order!.SummarySnapshot!.CreatedByAuthUserKey,
                x.Order.SummarySnapshot.CreatedByName))
            .ToListAsync(cancellationToken);

        foreach (var row in arrivedRows)
        {
            var status = row.TimeToUse.HasValue && DateTime.UtcNow > row.TimeToUse.Value
                ? UserWorkSegmentStatus.Late
                : UserWorkSegmentStatus.Pending;

            segments.Add(CreateSegment(
                summaryDate,
                UserWorkRoleGroup.Production,
                UserWorkMetricType.NotCompleteAfterArrive,
                row.OrderId,
                row.SubOrderId,
                null,
                ResolveProfile(profiles, row.CreatedByAuthUserKey, row.CreatedByName),
                row.ArriveAt,
                null,
                row.TimeToUse,
                status));
        }
    }

    private async Task AddSubOrderWorkflowSegmentsAsync(
        ICollection<OrderWorkSegment> segments,
        ProfileLookup profiles,
        DateOnly summaryDate,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        var subOrders = await _context.OrderSubOrders
            .AsNoTracking()
            .Where(x =>
                (x.ConfirmAt.HasValue && x.ConfirmAt >= startUtc && x.ConfirmAt < endUtc) ||
                (x.PreparingAt.HasValue && x.PreparingAt >= startUtc && x.PreparingAt < endUtc) ||
                (x.ShipmentAt.HasValue && x.ShipmentAt >= startUtc && x.ShipmentAt < endUtc) ||
                (x.CompleteAt.HasValue && x.CompleteAt >= startUtc && x.CompleteAt < endUtc))
            .Select(x => new SubOrderWorkRow(
                x.OrderId,
                x.Id,
                x.LocationType,
                x.TransportMode,
                x.TimeToUse ?? (x.Order != null ? x.Order.TimeToUse : null),
                x.ConfirmByAuthUserKey,
                x.ConfirmByName,
                x.ConfirmAt,
                x.PreparingByAuthUserKey,
                x.PreparingByName,
                x.PreparingAt,
                x.ShipmentAt,
                x.CompleteAt))
            .ToListAsync(cancellationToken);

        foreach (var row in subOrders)
        {
            var roleGroup = ResolveRoleGroup(row.LocationType);
            var confirmActor = ResolveProfile(profiles, row.ConfirmByAuthUserKey, row.ConfirmByName);
            var preparingActor = ResolveProfile(profiles, row.PreparingByAuthUserKey, row.PreparingByName);

            if (row.ConfirmAt.HasValue && row.ConfirmAt.Value >= startUtc && row.ConfirmAt.Value < endUtc)
            {
                AddPointSegment(segments, summaryDate, roleGroup, UserWorkMetricType.ConfirmOrder, row.OrderId, row.SubOrderId, null, confirmActor, row.ConfirmAt.Value, row.TimeToUse);
            }

            if (row.PreparingAt.HasValue && row.PreparingAt.Value >= startUtc && row.PreparingAt.Value < endUtc)
            {
                AddPointSegment(segments, summaryDate, roleGroup, UserWorkMetricType.PreparingOrder, row.OrderId, row.SubOrderId, null, preparingActor, row.PreparingAt.Value, row.TimeToUse);
            }

            if (row.ShipmentAt.HasValue &&
                row.ShipmentAt.Value >= startUtc &&
                row.ShipmentAt.Value < endUtc &&
                !string.Equals(TransportMode.Normalize(row.TransportMode), TransportMode.Amr, StringComparison.OrdinalIgnoreCase))
            {
                AddPointSegment(segments, summaryDate, roleGroup, UserWorkMetricType.ShipmentOrder, row.OrderId, row.SubOrderId, null, preparingActor, row.ShipmentAt.Value, row.TimeToUse);
            }

            if (row.CompleteAt.HasValue &&
                row.CompleteAt.Value >= startUtc &&
                row.CompleteAt.Value < endUtc &&
                row.TimeToUse.HasValue)
            {
                var onTime = row.CompleteAt.Value <= row.TimeToUse.Value;
                segments.Add(CreateSegment(
                    summaryDate,
                    roleGroup,
                    onTime ? UserWorkMetricType.CompleteOnTime : UserWorkMetricType.CompleteLate,
                    row.OrderId,
                    row.SubOrderId,
                    null,
                    string.IsNullOrWhiteSpace(preparingActor.DisplayName) ? confirmActor : preparingActor,
                    row.TimeToUse.Value,
                    row.CompleteAt.Value,
                    row.TimeToUse.Value,
                    onTime ? UserWorkSegmentStatus.OnTime : UserWorkSegmentStatus.Late));
            }
        }
    }

    private async Task AddManualDeliverySegmentsAsync(
        ICollection<OrderWorkSegment> segments,
        ProfileLookup profiles,
        DateOnly summaryDate,
        DateTime startUtc,
        DateTime endUtc,
        CancellationToken cancellationToken)
    {
        var shipmentRows = await (
                from lot in _context.OrderSubItemPrepareLots.AsNoTracking()
                join subItem in _context.OrderSubItems.AsNoTracking()
                    on lot.OrderSubItemId equals subItem.Id
                join subOrder in _context.OrderSubOrders.AsNoTracking()
                    on subItem.OrderSubOrderId equals subOrder.Id
                where lot.ShipmentAt.HasValue &&
                      lot.ShipmentAt >= startUtc &&
                      lot.ShipmentAt < endUtc &&
                      !string.IsNullOrWhiteSpace(lot.ShipmentId) &&
                      subOrder.TransportMode == TransportMode.Manual
                select new ManualShipmentRow(
                    subOrder.OrderId,
                    subOrder.Id,
                    lot.ShipmentId!,
                    lot.DeliveryBy,
                    lot.ShipmentAt!.Value,
                    subOrder.ArriveAt,
                    subOrder.TimeToUse ?? (subOrder.Order != null ? subOrder.Order.TimeToUse : null)))
            .ToListAsync(cancellationToken);

        foreach (var row in shipmentRows
                     .GroupBy(x => x.ShipmentId, StringComparer.OrdinalIgnoreCase)
                     .Select(group => group.OrderBy(x => x.ShipmentAt).First()))
        {
            AddPointSegment(
                segments,
                summaryDate,
                UserWorkRoleGroup.ManualDelivery,
                    UserWorkMetricType.ManualShipment,
                    row.OrderId,
                    row.SubOrderId,
                    row.ShipmentId,
                    ResolveProfile(profiles, row.DeliveryBy, row.DeliveryBy),
                    row.ArriveAt ?? row.ShipmentAt,
                    row.TimeToUse);
        }
    }

    private static List<UserWorkDailySummary> BuildSummaries(DateOnly summaryDate, IEnumerable<OrderWorkSegment> segments)
    {
        var now = DateTime.UtcNow;
        return segments
            .GroupBy(x => new
            {
                x.RoleGroup,
                x.MetricType,
                x.UserAuthUserKey,
                x.UserDisplayName,
                x.RoleName,
                x.DepartmentName
            })
            .Select(group => new UserWorkDailySummary
            {
                SummaryDate = summaryDate,
                RoleGroup = group.Key.RoleGroup,
                MetricType = group.Key.MetricType,
                UserAuthUserKey = group.Key.UserAuthUserKey,
                UserDisplayName = group.Key.UserDisplayName,
                RoleName = group.Key.RoleName,
                DepartmentName = group.Key.DepartmentName,
                TotalCount = group.Count(),
                OnTimeCount = group.Count(x => x.Status == UserWorkSegmentStatus.OnTime),
                LateCount = group.Count(x => x.Status == UserWorkSegmentStatus.Late),
                PendingCount = group.Count(x => x.Status == UserWorkSegmentStatus.Pending),
                AvgDurationSeconds = AverageDuration(group),
                UpdatedAt = now
            })
            .ToList();
    }

    private static int? AverageDuration(IEnumerable<OrderWorkSegment> segments)
    {
        var durations = segments
            .Where(x => x.DurationSeconds.HasValue)
            .Select(x => x.DurationSeconds!.Value)
            .ToList();

        return durations.Count == 0
            ? null
            : (int)Math.Round(durations.Average());
    }

    private static void AddPointSegment(
        ICollection<OrderWorkSegment> segments,
        DateOnly summaryDate,
        string roleGroup,
        string metricType,
        int orderId,
        int? subOrderId,
        string? shipmentId,
        UserProfile profile,
        DateTime eventAt,
        DateTime? dueAt = null)
    {
        segments.Add(CreateSegment(
            summaryDate,
            roleGroup,
            metricType,
            orderId,
            subOrderId,
            shipmentId,
            profile,
            eventAt,
            eventAt,
            dueAt,
            ResolveFinishedStatus(eventAt, dueAt)));
    }

    private static OrderWorkSegment CreateSegment(
        DateOnly summaryDate,
        string roleGroup,
        string metricType,
        int orderId,
        int? subOrderId,
        string? shipmentId,
        UserProfile profile,
        DateTime startedAt,
        DateTime? finishedAt,
        DateTime? dueAt,
        string status)
    {
        return new OrderWorkSegment
        {
            SegmentDate = summaryDate,
            RoleGroup = roleGroup,
            MetricType = metricType,
            OrderId = orderId,
            SubOrderId = subOrderId,
            ShipmentId = string.IsNullOrWhiteSpace(shipmentId) ? null : shipmentId.Trim(),
            UserAuthUserKey = profile.AuthUserKey,
            UserDisplayName = profile.DisplayName,
            RoleName = profile.RoleName,
            DepartmentName = profile.DepartmentName,
            StartedAt = startedAt,
            FinishedAt = finishedAt,
            DueAt = dueAt,
            Status = status,
            DurationSeconds = finishedAt.HasValue
                ? Math.Max(0, (int)Math.Round((finishedAt.Value - startedAt).TotalSeconds))
                : null,
            UpdatedAt = DateTime.UtcNow
        };
    }

    private static string ResolveFinishedStatus(DateTime finishedAt, DateTime? dueAt)
    {
        if (!dueAt.HasValue)
        {
            return UserWorkSegmentStatus.Done;
        }

        return finishedAt <= dueAt.Value
            ? UserWorkSegmentStatus.OnTime
            : UserWorkSegmentStatus.Late;
    }

    private static string ResolveRoleGroup(string? locationType)
    {
        var key = LocationTypeMapper.ToPermissionKey(locationType);
        return key switch
        {
            LocationTypeMapper.WorkInProcess => UserWorkRoleGroup.Wip,
            LocationTypeMapper.Warehouse => UserWorkRoleGroup.Warehouse,
            LocationTypeMapper.Busrun => UserWorkRoleGroup.Busrun,
            LocationTypeMapper.Smt => UserWorkRoleGroup.Smt,
            LocationTypeMapper.Ptm => UserWorkRoleGroup.Ptm,
            _ => UserWorkRoleGroup.Other
        };
    }

    private async Task<ProfileLookup> LoadProfilesAsync(CancellationToken cancellationToken)
    {
        var users = await _context.AppUsers
            .AsNoTracking()
            .Include(x => x.Department)
            .Select(x => new UserProfile(
                x.AuthUserKey,
                x.DisplayName,
                x.RoleName,
                x.Department != null ? x.Department.DepartmentName : string.Empty))
            .ToListAsync(cancellationToken);

        return new ProfileLookup(
            users
                .Where(x => !string.IsNullOrWhiteSpace(x.AuthUserKey))
                .GroupBy(x => x.AuthUserKey, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase),
            users
                .Where(x => !string.IsNullOrWhiteSpace(x.DisplayName))
                .GroupBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(x => x.Key, x => x.First(), StringComparer.OrdinalIgnoreCase));
    }

    private static UserProfile ResolveProfile(
        ProfileLookup profiles,
        string? authUserKey,
        string? displayName,
        string fallbackRoleGroup = UserWorkRoleGroup.Other)
    {
        var key = authUserKey?.Trim() ?? string.Empty;
        var name = displayName?.Trim() ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(key) &&
            profiles.ByAuthUserKey.TryGetValue(key, out var byKey))
        {
            return byKey;
        }

        if (!string.IsNullOrWhiteSpace(name) &&
            profiles.ByDisplayName.TryGetValue(name, out var byName))
        {
            return byName;
        }

        if (string.Equals(key, "SYSTEM", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(name, "SYSTEM", StringComparison.OrdinalIgnoreCase))
        {
            return new UserProfile("SYSTEM", "SYSTEM", UserWorkRoleGroup.System, UserWorkRoleGroup.System);
        }

        var fallbackName = string.IsNullOrWhiteSpace(name)
            ? (string.IsNullOrWhiteSpace(key) ? "UNKNOWN" : key)
            : name;

        return new UserProfile(key, fallbackName, fallbackRoleGroup, string.Empty);
    }

    private static DateTime ToBangkokStartUtc(DateOnly date)
    {
        var localDateTime = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(localDateTime, BangkokTimeZone);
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

    private sealed record ProfileLookup(
        IReadOnlyDictionary<string, UserProfile> ByAuthUserKey,
        IReadOnlyDictionary<string, UserProfile> ByDisplayName);

    private sealed record UserProfile(string AuthUserKey, string DisplayName, string RoleName, string DepartmentName);

    private sealed record ProductionOrderRow(
        int OrderId,
        string CurrentStatus,
        DateTime CreatedAt,
        string CreatedByAuthUserKey,
        string CreatedByName,
        DateTime? CancelAt,
        string? CancelByName,
        DateTime? CompleteAt,
        string? CompleteByAuthUserKey,
        string? CompleteByName,
        DateTime? TimeToUse);

    private sealed record ProductionArriveRow(
        int OrderId,
        int SubOrderId,
        DateTime ArriveAt,
        DateTime? TimeToUse,
        string CreatedByAuthUserKey,
        string CreatedByName);

    private sealed record SubOrderWorkRow(
        int OrderId,
        int SubOrderId,
        string LocationType,
        string? TransportMode,
        DateTime? TimeToUse,
        string ConfirmByAuthUserKey,
        string ConfirmByName,
        DateTime? ConfirmAt,
        string PreparingByAuthUserKey,
        string PreparingByName,
        DateTime? PreparingAt,
        DateTime? ShipmentAt,
        DateTime? CompleteAt);

    private sealed record ManualShipmentRow(
        int OrderId,
        int SubOrderId,
        string ShipmentId,
        string? DeliveryBy,
        DateTime ShipmentAt,
        DateTime? ArriveAt,
        DateTime? TimeToUse);
}
