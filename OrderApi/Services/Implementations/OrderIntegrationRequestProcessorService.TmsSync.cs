using Microsoft.EntityFrameworkCore;
using OrderApi.Domain;
using OrderApi.Services.Common;

namespace OrderApi.Services.Implementations;

public partial class OrderIntegrationRequestProcessorService
{
    private async Task<ServiceResult> SyncOrderToTmsAsync(int orderId, CancellationToken cancellationToken)
    {
        var order = await _context.Orders
            .AsSplitQuery()
            .Include(o => o.OrderItems)
                .ThenInclude(i => i.SubItems)
                    .ThenInclude(i => i.PrepareLots)
            .Include(o => o.SubOrders)
                .ThenInclude(s => s.SubItems)
                    .ThenInclude(i => i.PrepareLots)
            .FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);

        if (order == null)
        {
            return new ServiceResult(ServiceResultType.NotFound, "Order not found.");
        }

        if (order.CurrentStatus != OrderStatusMapper.ToDb(OrderStatus.SHIPMENT))
        {
            return new ServiceResult(ServiceResultType.ValidationError, "Only SHIPMENT orders can be synced to TMS.");
        }

        if (string.Equals(order.TmsDispatchSyncStatus, TmsDispatchSyncSucceeded, StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(order.TmsOrderNo))
        {
            return new ServiceResult(ServiceResultType.Success);
        }

        var tmsResult = await _tmsDispatchClient.CreatePreparingDispatchAsync(order, cancellationToken: cancellationToken);
        order.TmsDispatchLastSyncAt = DateTime.UtcNow;
        order.UpdatedAt = DateTime.UtcNow;

        if (!tmsResult.IsSuccess || tmsResult.Data == null)
        {
            order.TmsDispatchSyncStatus = TmsDispatchSyncFailed;
            order.TmsDispatchLastError = tmsResult.ErrorMessage ?? "Cannot create delivery order in TMS.";
            await _context.SaveChangesAsync(cancellationToken);
            return new ServiceResult(ServiceResultType.ValidationError, order.TmsDispatchLastError);
        }

        order.TmsOrderNo = tmsResult.Data.DispatchRef;
        foreach (var subOrder in order.SubOrders)
        {
            subOrder.TmsOrderNo = tmsResult.Data.DispatchRef;
        }
        order.TmsDispatchSyncStatus = TmsDispatchSyncSucceeded;
        order.TmsDispatchLastError = null;
        await _context.SaveChangesAsync(cancellationToken);
        return new ServiceResult(ServiceResultType.Success);
    }
}
