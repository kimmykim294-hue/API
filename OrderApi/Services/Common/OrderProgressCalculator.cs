using OrderApi.Domain;
using OrderApi.Models;

namespace OrderApi.Services.Common;

public static class OrderProgressCalculator
{
    public static int CalculateSubOrderProgress(string? currentStatus)
    {
        return MapStatusToProgress(currentStatus);
    }

    public static int CalculateOrderProgress(IEnumerable<OrderSubOrder>? subOrders)
    {
        var progressValues = (subOrders ?? Enumerable.Empty<OrderSubOrder>())
            .Select(x => CalculateSubOrderProgress(x?.CurrentStatus))
            .ToList();

        if (progressValues.Count == 0)
        {
            return 0;
        }

        return (int)Math.Round(
            progressValues.Average(),
            MidpointRounding.AwayFromZero);
    }

    public static int CalculateOrderProgressFromStatus(string? currentStatus)
    {
        return MapStatusToProgress(currentStatus);
    }

    private static int MapStatusToProgress(string? currentStatus)
    {
        var normalizedStatus = currentStatus?.Trim().ToUpperInvariant();
        return normalizedStatus switch
        {
            null or "" => 0,
            nameof(OrderStatus.PENDING) => 0,
            nameof(OrderStatus.ORDER_PLACED) => 0,
            nameof(OrderStatus.PREPARING) => 30,
            nameof(OrderStatus.SHIPMENT) => 60,
            nameof(OrderStatus.SHIPMENT_PARTIAL) => 80,
            nameof(OrderStatus.COMPLETE) => 100,
            nameof(OrderStatus.CANCEL) => 100,
            nameof(OrderStatus.REJECT) => 100,
            _ => 0
        };
    }
}
