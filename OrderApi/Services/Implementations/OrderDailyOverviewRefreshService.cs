using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Models;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class OrderDailyOverviewRefreshService : IOrderDailyOverviewRefreshService
{
    private static readonly TimeZoneInfo BangkokTimeZone = ResolveBangkokTimeZone();
    private readonly AppDbContext _context;

    public OrderDailyOverviewRefreshService(AppDbContext context)
    {
        _context = context;
    }

    public async Task RefreshDateAsync(DateOnly summaryDate, CancellationToken cancellationToken = default)
    {
        await RefreshDatesAsync(new[] { summaryDate }, cancellationToken);
    }

    public async Task RefreshDatesAsync(IEnumerable<DateOnly> summaryDates, CancellationToken cancellationToken = default)
    {
        var normalizedDates = summaryDates
            .Distinct()
            .OrderBy(x => x)
            .ToList();

        if (normalizedDates.Count == 0)
        {
            return;
        }

        var existingSummaries = await _context.OrderDailyOverviewSummaries
            .Where(x => normalizedDates.Contains(x.SummaryDate))
            .ToDictionaryAsync(x => x.SummaryDate, cancellationToken);

        foreach (var summaryDate in normalizedDates)
        {
            var calculated = await CalculateSummaryAsync(summaryDate, cancellationToken);
            if (!existingSummaries.TryGetValue(summaryDate, out var summary))
            {
                summary = new OrderDailyOverviewSummary
                {
                    SummaryDate = summaryDate
                };
                _context.OrderDailyOverviewSummaries.Add(summary);
                existingSummaries[summaryDate] = summary;
            }

            ApplySummary(summary, calculated);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task<OrderDailyOverviewCalculatedSummary> CalculateSummaryAsync(
        DateOnly summaryDate,
        CancellationToken cancellationToken)
    {
        var startUtc = ToBangkokStartUtc(summaryDate);
        var endUtcExclusive = ToBangkokStartUtc(summaryDate.AddDays(1));
        var completeStatus = OrderStatusMapper.ToDb(OrderStatus.COMPLETE);
        var cancelStatus = OrderStatusMapper.ToDb(OrderStatus.CANCEL);

        var orderRows = await _context.OrderSummarySnapshots
            .AsNoTracking()
            .Where(x => x.CreatedAt >= startUtc && x.CreatedAt < endUtcExclusive)
            .Select(x => new OrderDailyOverviewOrderRow(
                x.OrderId,
                x.CurrentStatus,
                x.TimeToUse,
                x.CompleteAt))
            .ToListAsync(cancellationToken);

        var deliveryRows = await (
                from lot in _context.OrderSubItemPrepareLots.AsNoTracking()
                join subItem in _context.OrderSubItems.AsNoTracking()
                    on lot.OrderSubItemId equals subItem.Id
                join subOrder in _context.OrderSubOrders.AsNoTracking()
                    on subItem.OrderSubOrderId equals subOrder.Id
                where !string.IsNullOrWhiteSpace(lot.ShipmentId)
                select new
                {
                    ShipmentId = lot.ShipmentId!,
                    EffectiveAt = lot.ShipmentAt ?? lot.CreatedAt,
                    TransportMode = subOrder.TransportMode
                })
            .Where(x => x.EffectiveAt >= startUtc && x.EffectiveAt < endUtcExclusive)
            .ToListAsync(cancellationToken);

        var shipmentGroups = deliveryRows
            .GroupBy(x => x.ShipmentId, StringComparer.OrdinalIgnoreCase)
            .Select(group => new
            {
                EffectiveAt = group.Min(x => x.EffectiveAt),
                TransportMode = group.Select(x => x.TransportMode).FirstOrDefault()
            })
            .ToList();

        var totalDeliveryRounds = shipmentGroups.Count;
        var amrShipments = shipmentGroups.Count(x => string.Equals(TransportMode.Normalize(x.TransportMode), TransportMode.Amr, StringComparison.OrdinalIgnoreCase));
        var manualShipments = shipmentGroups.Count(x => string.Equals(TransportMode.Normalize(x.TransportMode), TransportMode.Manual, StringComparison.OrdinalIgnoreCase));

        var cancelCount = await _context.OrderSummarySnapshots
            .AsNoTracking()
            .Where(x => x.CancelAt.HasValue && x.CancelAt >= startUtc && x.CancelAt < endUtcExclusive)
            .Select(x => x.OrderId)
            .Distinct()
            .CountAsync(cancellationToken);

        var statusCounts = orderRows
            .GroupBy(x => x.CurrentStatus, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(x => x.Key, x => x.Count(), StringComparer.OrdinalIgnoreCase);

        return new OrderDailyOverviewCalculatedSummary(
            TotalOrders: orderRows.Count,
            CompletedOnTime: orderRows.Count(IsCompletedOnTime),
            CompletedLate: orderRows.Count(IsCompletedLate),
            OrdersNotComplete: orderRows.Count(x => !IsComplete(x, completeStatus) && !IsComplete(x, cancelStatus)),
            TotalDeliveryRounds: totalDeliveryRounds,
            AmrOrders: amrShipments,
            ManualOrders: manualShipments,
            OrderPlacedCount: GetStatusCount(statusCounts, OrderStatus.PENDING),
            PreparingCount: 0,
            ShipmentCount: GetStatusCount(statusCounts, OrderStatus.SHIPMENT),
            ShipmentPartialCount: GetStatusCount(statusCounts, OrderStatus.SHIPMENT_PARTIAL),
            CompleteCount: GetStatusCount(statusCounts, OrderStatus.COMPLETE),
            CancelCount: cancelCount,
            RejectCount: 0);
    }

    private static void ApplySummary(
        OrderDailyOverviewSummary summary,
        OrderDailyOverviewCalculatedSummary calculated)
    {
        summary.TotalOrders = calculated.TotalOrders;
        summary.CompletedOnTime = calculated.CompletedOnTime;
        summary.CompletedLate = calculated.CompletedLate;
        summary.OrdersNotComplete = calculated.OrdersNotComplete;
        summary.TotalDeliveryRounds = calculated.TotalDeliveryRounds;
        summary.AmrOrders = calculated.AmrOrders;
        summary.ManualOrders = calculated.ManualOrders;
        summary.OrderPlacedCount = calculated.OrderPlacedCount;
        summary.PreparingCount = calculated.PreparingCount;
        summary.ShipmentCount = calculated.ShipmentCount;
        summary.ShipmentPartialCount = calculated.ShipmentPartialCount;
        summary.CompleteCount = calculated.CompleteCount;
        summary.CancelCount = calculated.CancelCount;
        summary.RejectCount = calculated.RejectCount;
        summary.UpdatedAt = DateTime.UtcNow;
    }

    private static int GetStatusCount(
        IReadOnlyDictionary<string, int> statusCounts,
        OrderStatus status)
    {
        return statusCounts.TryGetValue(OrderStatusMapper.ToDb(status), out var count) ? count : 0;
    }

    private static bool IsCompletedOnTime(OrderDailyOverviewOrderRow order)
    {
        return IsComplete(order, OrderStatusMapper.ToDb(OrderStatus.COMPLETE)) &&
               order.TimeToUse.HasValue &&
               order.CompleteAt.HasValue &&
               order.CompleteAt.Value <= order.TimeToUse.Value;
    }

    private static bool IsCompletedLate(OrderDailyOverviewOrderRow order)
    {
        return IsComplete(order, OrderStatusMapper.ToDb(OrderStatus.COMPLETE)) &&
               order.TimeToUse.HasValue &&
               order.CompleteAt.HasValue &&
               order.CompleteAt.Value > order.TimeToUse.Value;
    }

    private static bool IsComplete(OrderDailyOverviewOrderRow order, string completeStatus)
    {
        return string.Equals(order.CurrentStatus, completeStatus, StringComparison.OrdinalIgnoreCase);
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

    private sealed record OrderDailyOverviewOrderRow(
        int OrderId,
        string CurrentStatus,
        DateTime? TimeToUse,
        DateTime? CompleteAt);

    private sealed record OrderDailyOverviewCalculatedSummary(
        int TotalOrders,
        int CompletedOnTime,
        int CompletedLate,
        int OrdersNotComplete,
        int TotalDeliveryRounds,
        int AmrOrders,
        int ManualOrders,
        int OrderPlacedCount,
        int PreparingCount,
        int ShipmentCount,
        int ShipmentPartialCount,
        int CompleteCount,
        int CancelCount,
        int RejectCount);
}
