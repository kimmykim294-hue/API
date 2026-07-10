using OrderApi.Domain;
using OrderApi.Models;

namespace OrderApi.Services.Common;

public static class OrderStatusCalculator
{
    public static string CalculateParentStatus(IEnumerable<OrderSubOrder>? subOrders, string? fallbackStatus = null)
    {
        var statuses = (subOrders ?? Enumerable.Empty<OrderSubOrder>())
            .Select(x => NormalizeStatus(x?.CurrentStatus))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x!)
            .ToList();

        if (statuses.Count == 0)
        {
            return NormalizeStatus(fallbackStatus) ?? OrderStatusMapper.ToDb(OrderStatus.PENDING);
        }

        if (statuses.All(x => x == OrderStatusMapper.ToDb(OrderStatus.CANCEL)))
        {
            return OrderStatusMapper.ToDb(OrderStatus.CANCEL);
        }

        if (statuses.All(x => x == OrderStatusMapper.ToDb(OrderStatus.COMPLETE)))
        {
            return OrderStatusMapper.ToDb(OrderStatus.COMPLETE);
        }

        if (statuses.All(x => x == OrderStatusMapper.ToDb(OrderStatus.REJECT)))
        {
            return OrderStatusMapper.ToDb(OrderStatus.REJECT);
        }

        if (statuses.Any(x =>
                x == OrderStatusMapper.ToDb(OrderStatus.COMPLETE) ||
                x == OrderStatusMapper.ToDb(OrderStatus.SHIPMENT_PARTIAL)))
        {
            return OrderStatusMapper.ToDb(OrderStatus.SHIPMENT_PARTIAL);
        }

        if (statuses.Any(x => x == OrderStatusMapper.ToDb(OrderStatus.SHIPMENT)))
        {
            return OrderStatusMapper.ToDb(OrderStatus.SHIPMENT);
        }

        return OrderStatusMapper.ToDb(OrderStatus.PENDING);
    }

    private static string? NormalizeStatus(string? status)
    {
        return string.IsNullOrWhiteSpace(status) ? null : status.Trim().ToUpperInvariant();
    }
}
