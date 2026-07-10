using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Models;
using OrderApi.Realtime;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class OrderLotStateSyncService : IOrderLotStateSyncService
{
    private const int ReceivedLotSyncBatchSize = 500;
    private readonly AppDbContext _context;
    private readonly IRealtimePublisher _realtimePublisher;

    public OrderLotStateSyncService(
        AppDbContext context,
        IRealtimePublisher realtimePublisher)
    {
        _context = context;
        _realtimePublisher = realtimePublisher;
    }

    public async Task<IReadOnlyCollection<int>> SyncOrdersWithReceivedLotsAsync(CancellationToken cancellationToken = default)
    {
        var excludedStatuses = new[]
        {
            OrderStatusMapper.ToDb(OrderStatus.CANCEL),
            OrderStatusMapper.ToDb(OrderStatus.REJECT)
        };

        var orderIds = await _context.OrderSubItemPrepareLots
            .AsNoTracking()
            .Where(x => x.ReceivedAt.HasValue || !string.IsNullOrWhiteSpace(x.Status))
            .Where(x => x.OrderSubItem != null && x.OrderSubItem.OrderSubOrder != null && x.OrderSubItem.OrderSubOrder.Order != null)
            .Where(x => !excludedStatuses.Contains(x.OrderSubItem!.OrderSubOrder!.Order!.CurrentStatus))
            .Select(x => x.OrderSubItem!.OrderSubOrder!.OrderId)
            .Distinct()
            .OrderBy(x => x)
            .Take(ReceivedLotSyncBatchSize)
            .ToListAsync(cancellationToken);

        return await SyncOrdersAsync(orderIds, cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyCollection<int>> SyncOrdersAsync(
        IEnumerable<int> orderIds,
        DateTime? stepAt = null,
        string? actionByName = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedOrderIds = orderIds
            .Where(x => x > 0)
            .Distinct()
            .ToList();

        if (normalizedOrderIds.Count == 0)
        {
            return [];
        }

        var orders = await _context.Orders
            .AsSplitQuery()
            .Include(x => x.OrderStepLogs)
            .Include(x => x.SubOrders)
                .ThenInclude(x => x.SubItems)
                    .ThenInclude(x => x.PrepareLots)
            .Where(x => normalizedOrderIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        var changedOrderIds = new List<int>();
        var realtimeEvents = new List<OrderStatusChangedRealtimeDto>();
        foreach (var order in orders)
        {
            var changed = false;
            foreach (var subOrder in order.SubOrders)
            {
                var previousSubOrderStatus = subOrder.CurrentStatus;
                var nextSubOrderStatus = CalculateSubOrderStatusFromLots(subOrder);
                if (subOrder.CurrentStatus != nextSubOrderStatus)
                {
                    var activityAt = DateTime.UtcNow;
                    subOrder.CurrentStatus = nextSubOrderStatus;
                    subOrder.LastActivityAt = stepAt ?? activityAt;
                    subOrder.UpdatedAt = activityAt;
                    if (nextSubOrderStatus == OrderStatusMapper.ToDb(OrderStatus.COMPLETE))
                    {
                        subOrder.CompleteAt = stepAt
                            ?? GetAllPrepareLotStates(subOrder).Where(x => x.ReceivedAt.HasValue).Select(x => x.ReceivedAt).Max()
                            ?? DateTime.UtcNow;
                    }
                    changed = true;
                    realtimeEvents.Add(CreateSubOrderStatusChangedEvent(
                        order,
                        subOrder,
                        previousSubOrderStatus,
                        stepAt ?? activityAt));
                }
            }

            var previousOrderStatus = order.CurrentStatus;
            var nextOrderStatus = OrderStatusCalculator.CalculateParentStatus(order.SubOrders, order.CurrentStatus);
            if (order.CurrentStatus != nextOrderStatus)
            {
                order.CurrentStatus = nextOrderStatus;
                changed = true;
                realtimeEvents.Add(CreateOrderStatusChangedEvent(
                    order,
                    previousOrderStatus,
                    stepAt ?? DateTime.UtcNow));
            }

            if (nextOrderStatus == OrderStatusMapper.ToDb(OrderStatus.COMPLETE) &&
                !order.OrderStepLogs.Any(x => x.StepName == OrderStatusMapper.ToDb(OrderStatus.COMPLETE)))
            {
                var lotStates = GetAllPrepareLotStates(order).ToList();
                var completedAt = stepAt
                    ?? lotStates
                        .Where(x => x.ReceivedAt.HasValue)
                        .Select(x => x.ReceivedAt)
                        .Max()
                    ?? DateTime.UtcNow;

                var latestReceiver = lotStates
                    .Where(x =>
                        !string.IsNullOrWhiteSpace(x.ReceivedBy) ||
                        !string.IsNullOrWhiteSpace(x.ReceivedByAuthUserKey))
                    .OrderByDescending(x => x.ReceivedAt ?? DateTime.MinValue)
                    .FirstOrDefault();
                var completedBy = !string.IsNullOrWhiteSpace(actionByName)
                    ? actionByName.Trim()
                    : latestReceiver?.ReceivedBy?.Trim() ?? "SYSTEM";

                order.OrderStepLogs.Add(new OrderStepLog
                {
                    OrderId = order.Id,
                    StepName = OrderStatusMapper.ToDb(OrderStatus.COMPLETE),
                    ActionStatus = previousOrderStatus == nextOrderStatus ? "SYNCED" : "CONFIRMED",
                    StepAt = completedAt,
                    ActionByAuthUserKey = latestReceiver?.ReceivedByAuthUserKey?.Trim() ?? string.Empty,
                    ActionByName = completedBy
                });
                changed = true;
            }

            if (changed)
            {
                changedOrderIds.Add(order.Id);
            }
        }

        if (changedOrderIds.Count > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);
            foreach (var realtimeEvent in realtimeEvents)
            {
                await _realtimePublisher.PublishOrderStatusChangedAsync(realtimeEvent, cancellationToken);
            }
        }

        return changedOrderIds;
    }

    private static string CalculateSubOrderStatusFromLots(OrderSubOrder subOrder)
    {
        if (subOrder.CurrentStatus == OrderStatusMapper.ToDb(OrderStatus.CANCEL) ||
            subOrder.CurrentStatus == OrderStatusMapper.ToDb(OrderStatus.REJECT))
        {
            return subOrder.CurrentStatus;
        }

        var lots = GetAllPrepareLotStates(subOrder).ToList();
        if (lots.Count == 0)
        {
            return subOrder.CurrentStatus;
        }

        if (lots.All(IsDeliveredLot))
        {
            return OrderStatusMapper.ToDb(OrderStatus.COMPLETE);
        }

        if (lots.Any(IsDeliveredLot) || lots.Any(IsRejectedLot))
        {
            return OrderStatusMapper.ToDb(OrderStatus.SHIPMENT_PARTIAL);
        }

        if (lots.Any(HasShipmentActivity))
        {
            return OrderStatusMapper.ToDb(OrderStatus.SHIPMENT);
        }

        return subOrder.CurrentStatus;
    }

    private static bool IsDeliveredLot(LotState lot)
    {
        return string.IsNullOrWhiteSpace(lot.RejectReason) &&
               (IsLotStatus(lot, PrepareLotStatus.Delivered) ||
                lot.ReceivedAt.HasValue);
    }

    private static bool IsLotStatus(LotState lot, string status)
    {
        return string.Equals(lot.Status, status, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsRejectedLot(LotState lot)
    {
        return IsLotStatus(lot, PrepareLotStatus.Reject) ||
               !string.IsNullOrWhiteSpace(lot.RejectReason);
    }

    private static bool HasShipmentActivity(LotState lot)
    {
        return !string.IsNullOrWhiteSpace(lot.ShipmentId) ||
               lot.ShipmentAt.HasValue ||
               IsLotStatus(lot, PrepareLotStatus.Picked) ||
               IsLotStatus(lot, PrepareLotStatus.Arrived);
    }

    private static IEnumerable<LotState> GetAllPrepareLotStates(Order order)
    {
        return order.SubOrders
            .SelectMany(x => x.SubItems)
            .SelectMany(x => x.PrepareLots)
            .Select(ToLotState);
    }

    private static IEnumerable<LotState> GetAllPrepareLotStates(OrderSubOrder subOrder)
    {
        return subOrder.SubItems
            .SelectMany(x => x.PrepareLots)
            .Select(ToLotState);
    }

    private static LotState ToLotState(OrderSubItemPrepareLot lot)
    {
        return new LotState(
            lot.Status,
            lot.ShipmentId,
            lot.ShipmentAt,
            lot.ReceivedAt,
            lot.ReceivedBy,
            lot.ReceivedByAuthUserKey,
            lot.RejectReason);
    }

    private static OrderStatusChangedRealtimeDto CreateOrderStatusChangedEvent(
        Order order,
        string previousStatus,
        DateTime changedAt)
    {
        return new OrderStatusChangedRealtimeDto
        {
            EventType = RealtimeEventNames.OrderStatusChanged,
            OrderId = order.Id,
            SubOrderId = null,
            OrderNo = order.OrderNo,
            SubOrderNo = null,
            Line = order.Line,
            LocationType = "Order",
            DropoffStation = order.DropoffStation,
            CreatedByAuthUserKey = order.CreatedByAuthUserKey,
            PreviousStatus = previousStatus,
            CurrentStatus = order.CurrentStatus,
            ProgressPercent = OrderProgressCalculator.CalculateOrderProgress(order.SubOrders),
            ChangedAt = changedAt
        };
    }

    private static OrderStatusChangedRealtimeDto CreateSubOrderStatusChangedEvent(
        Order order,
        OrderSubOrder subOrder,
        string previousStatus,
        DateTime changedAt)
    {
        return new OrderStatusChangedRealtimeDto
        {
            EventType = RealtimeEventNames.OrderStatusChanged,
            OrderId = order.Id,
            SubOrderId = subOrder.Id,
            OrderNo = order.OrderNo,
            SubOrderNo = subOrder.SubOrderNo,
            Line = order.Line,
            LocationType = subOrder.LocationType,
            DropoffStation = order.DropoffStation,
            CreatedByAuthUserKey = order.CreatedByAuthUserKey,
            PreviousStatus = previousStatus,
            CurrentStatus = subOrder.CurrentStatus,
            ProgressPercent = OrderProgressCalculator.CalculateSubOrderProgress(subOrder.CurrentStatus),
            ChangedAt = changedAt
        };
    }

    private sealed record LotState(
        string? Status,
        string? ShipmentId,
        DateTime? ShipmentAt,
        DateTime? ReceivedAt,
        string? ReceivedBy,
        string? ReceivedByAuthUserKey,
        string? RejectReason);
}
