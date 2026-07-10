using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Models;

namespace OrderApi.Services.Common;

public static class OrderParentStatusSyncer
{
    public static async Task<bool> SyncAsync(AppDbContext context, int orderId, CancellationToken cancellationToken = default)
    {
        var order = await context.Orders
            .Include(x => x.SubOrders)
            .FirstOrDefaultAsync(x => x.Id == orderId, cancellationToken);

        if (order == null || order.SubOrders.Count == 0)
        {
            return false;
        }

        var nextStatus = OrderStatusCalculator.CalculateParentStatus(order.SubOrders, order.CurrentStatus);
        if (nextStatus == order.CurrentStatus)
        {
            return false;
        }

        order.CurrentStatus = nextStatus;
        order.UpdatedAt = DateTime.UtcNow;
        return true;
    }
}
