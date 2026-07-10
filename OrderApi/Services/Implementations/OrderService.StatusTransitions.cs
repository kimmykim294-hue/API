using Microsoft.EntityFrameworkCore;
using OrderApi.Authorization;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;
using System.Text.Json;

namespace OrderApi.Services.Implementations;

public partial class OrderService
{
    public async Task<ServiceResult> ConfirmPreparingAsync(int id, ConfirmPreparingDto dto)
    {
        var currentUser = GetCurrentUserFromToken();
        if (!currentUser.IsSuccess)
        {
            return new ServiceResult(ServiceResultType.ValidationError, currentUser.ErrorMessage);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var order = await _context.Orders
            .Include(o => o.OrderItems)
            .Include(o => o.SubOrders)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "Order not found.");
        }

        if (order.CurrentStatus != OrderStatusMapper.ToDb(OrderStatus.PENDING))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "Only PENDING can be changed to PREPARING.");
        }

        if (!order.TimeToUse.HasValue)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "TimeToUse is required before confirming order.");
        }

        if (!IsWarehouseMaterialRequestSynced(order))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "Warehouse material request must be synced successfully before confirming order. Please retry warehouse material request first.");
        }

        var confirmState = OrderTimingCalculator.CalculateConfirmPreparingWindowState(
            order.TimeToUse,
            order.CurrentStatus);
        if (!confirmState.CanConfirmNow)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(
                ServiceResultType.ValidationError,
                $"Order can be confirmed only within {OrderTimingCalculator.ConfirmPreparingWindowMinutes} minutes before TimeToUse. Confirm available at {confirmState.ConfirmAvailableAt:O}.");
        }

        var previousStatus = order.CurrentStatus;
        var confirmAt = dto.ConfirmAt ?? DateTime.UtcNow;

        order.CurrentStatus = OrderStatusMapper.ToDb(OrderStatus.PREPARING);
        order.UpdatedAt = DateTime.UtcNow;
        order.TmsOrderNo = null;
        foreach (var subOrder in order.SubOrders)
        {
            subOrder.LastActivityAt = confirmAt;
        }

        _context.OrderStepLogs.Add(await CreateOrderStepLogAsync(
            order.Id,
            OrderStatusMapper.ToDb(OrderStatus.PREPARING),
            "CONFIRMED",
            confirmAt,
            currentUser.Data!));

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        await EnqueueOrderReadModelRefreshAsync(order.Id);

        await PublishOrderStatusChangedAsync(
            order,
            confirmAt,
            currentUser.Data!.AuthUserKey,
            previousStatus);

        return new ServiceResult(ServiceResultType.Success);
    }

    public async Task<ServiceResult> SubmitPreparingAsync(int id, SubmitPreparingDto dto)
    {
        await Task.CompletedTask;
        return new ServiceResult(
            ServiceResultType.ValidationError,
            "Order-level submit preparing is deprecated. Use /api/sub-orders/{id}/prepare/submit.");
    }

    public async Task<ServiceResult> CancelOrderAsync(int id, CancelOrderDto dto)
    {
        var currentUser = GetCurrentUserFromToken();
        if (!currentUser.IsSuccess)
        {
            return new ServiceResult(ServiceResultType.ValidationError, currentUser.ErrorMessage);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var order = await _context.Orders
            .AsSplitQuery()
            .Include(o => o.OrderItems)
            .Include(o => o.SubOrders)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order == null)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "Order not found.");
        }

        if (!await CanCurrentUserCancelOrderAsync(order))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "You do not have permission to cancel order.");
        }

        if (order.CurrentStatus == OrderStatusMapper.ToDb(OrderStatus.CANCEL))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "Order is already CANCEL.");
        }

        if (order.CurrentStatus != OrderStatusMapper.ToDb(OrderStatus.PENDING) &&
            order.CurrentStatus != OrderStatusMapper.ToDb(OrderStatus.ORDER_PLACED))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(
                ServiceResultType.ValidationError,
                "Order can be cancelled only when status is PENDING or ORDER_PLACED.");
        }

        if (order.SubOrders.Any(x => x.CurrentStatus != OrderStatusMapper.ToDb(OrderStatus.ORDER_PLACED)))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(
                ServiceResultType.ValidationError,
                "Order can be cancelled only when every sub order is still ORDER_PLACED.");
        }

        var reservationIdsToRelease = GetReservationIdsToRelease(order.OrderItems);
        if (reservationIdsToRelease.Count > 0)
        {
            var releaseResult = await _warehouseStockService.ReleaseReservationsAsync(reservationIdsToRelease);
            if (!releaseResult.IsSuccess)
            {
                await transaction.RollbackAsync();
                return new ServiceResult(
                    ServiceResultType.ValidationError,
                    releaseResult.ErrorMessage ?? "Cannot release reservation from Warehouse API.");
            }
        }

        var previousStatus = order.CurrentStatus;
        var cancelAt = dto.CancelAt ?? DateTime.UtcNow;
        order.CurrentStatus = OrderStatusMapper.ToDb(OrderStatus.CANCEL);
        order.UpdatedAt = DateTime.UtcNow;
        foreach (var subOrder in order.SubOrders)
        {
            subOrder.CurrentStatus = OrderStatusMapper.ToDb(OrderStatus.CANCEL);
            subOrder.LastActivityAt = cancelAt;
            subOrder.UpdatedAt = DateTime.UtcNow;
        }

        var cancelLog = await CreateOrderStepLogAsync(
            order.Id,
            OrderStatusMapper.ToDb(OrderStatus.CANCEL),
            "CONFIRMED",
            cancelAt,
            currentUser.Data!);
        cancelLog.CancelReason = dto.Reason.Trim();
        _context.OrderStepLogs.Add(cancelLog);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        await EnqueueOrderReadModelRefreshAsync(order.Id);

        await PublishOrderStatusChangedAsync(
            order,
            cancelAt,
            currentUser.Data!.AuthUserKey,
            previousStatus);

        return new ServiceResult(ServiceResultType.Success);
    }

    private async Task<bool> CanCurrentUserCancelOrderAsync(Order order)
    {
        var profile = await GetCurrentUserProfileAsync();
        if (AccessRoles.IsAdmin(profile))
        {
            return true;
        }

        var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync();
        if (OrderPermissionRules.IsWipSupervisor(profile))
        {
            return !string.IsNullOrWhiteSpace(authUserKey) &&
                   (string.Equals(order.CreatedByAuthUserKey, authUserKey, StringComparison.OrdinalIgnoreCase) ||
                    order.SubOrders.Any(subOrder => OrderPermissionRules.IsWipLocationType(subOrder.LocationType)));
        }

        if (OrderPermissionRules.IsDepartmentScopedCancellationRole(profile, "Busrun"))
        {
            return order.SubOrders.Any(subOrder => OrderPermissionRules.IsBusrunLocationType(subOrder.LocationType));
        }

        if (OrderPermissionRules.IsDepartmentScopedCancellationRole(profile, "Warehouse"))
        {
            return order.SubOrders.Any(subOrder =>
                string.Equals(NormalizeLocationTypeKey(subOrder.LocationType), LocationTypeMapper.Warehouse, StringComparison.OrdinalIgnoreCase));
        }

        if (OrderPermissionRules.IsDepartmentScopedCancellationRole(profile, "SMT"))
        {
            return order.SubOrders.Any(subOrder =>
                string.Equals(NormalizeLocationTypeKey(subOrder.LocationType), LocationTypeMapper.Smt, StringComparison.OrdinalIgnoreCase));
        }

        if (OrderPermissionRules.IsDepartmentScopedCancellationRole(profile, "PTM"))
        {
            return order.SubOrders.Any(subOrder =>
                string.Equals(NormalizeLocationTypeKey(subOrder.LocationType), LocationTypeMapper.Ptm, StringComparison.OrdinalIgnoreCase));
        }

        return false;
    }

    private List<string> GetReservationIdsToRelease(IEnumerable<OrderItem> orderItems)
    {
        var reservationIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var orderItem in orderItems)
        {
            if (string.IsNullOrWhiteSpace(orderItem.ReservedLotsJson))
            {
                continue;
            }

            List<OrderItemReservedLotAllocation>? allocations;
            try
            {
                allocations = JsonSerializer.Deserialize<List<OrderItemReservedLotAllocation>>(orderItem.ReservedLotsJson);
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(
                    ex,
                    "Invalid ReservedLotsJson for order item {OrderItemId}; reservation ids cannot be released from this item.",
                    orderItem.Id);
                continue;
            }

            if (allocations == null)
            {
                continue;
            }

            foreach (var allocation in allocations)
            {
                if (string.IsNullOrWhiteSpace(allocation.ReservationId))
                {
                    continue;
                }

                var remainingReservedQty = allocation.ReservedQty - allocation.TransferredQty;
                if (remainingReservedQty <= 0)
                {
                    continue;
                }

                reservationIds.Add(allocation.ReservationId.Trim());
            }
        }

        return reservationIds.ToList();
    }

    public async Task<ServiceResult> RejectOrderAsync(int id, RejectOrderDto dto)
    {
        var currentUser = GetCurrentUserFromToken();
        if (!currentUser.IsSuccess)
        {
            return new ServiceResult(ServiceResultType.ValidationError, currentUser.ErrorMessage);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var order = await _context.Orders
            .AsSplitQuery()
            .Include(o => o.OrderItems)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order == null)
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.NotFound, "Order not found.");
        }

        if (order.CurrentStatus != OrderStatusMapper.ToDb(OrderStatus.SHIPMENT) &&
            order.CurrentStatus != OrderStatusMapper.ToDb(OrderStatus.SHIPMENT_PARTIAL))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "Only SHIPMENT or SHIPMENT_PARTIAL can be changed to REJECT.");
        }

        if (order.OrderItems.Any(x => x.QtyReceive > 0))
        {
            await transaction.RollbackAsync();
            return new ServiceResult(ServiceResultType.ValidationError, "Order cannot be rejected after any quantity has been received.");
        }

        var previousStatus = order.CurrentStatus;
        order.CurrentStatus = OrderStatusMapper.ToDb(OrderStatus.REJECT);
        order.UpdatedAt = DateTime.UtcNow;

        var rejectLog = await CreateOrderStepLogAsync(
            order.Id,
            OrderStatusMapper.ToDb(OrderStatus.REJECT),
            "CONFIRMED",
            dto.RejectAt ?? DateTime.UtcNow,
            currentUser.Data!);
        rejectLog.RejectReason = dto.Reason.Trim();
        _context.OrderStepLogs.Add(rejectLog);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        await EnqueueOrderReadModelRefreshAsync(order.Id);

        await PublishOrderStatusChangedAsync(
            order,
            dto.RejectAt ?? DateTime.UtcNow,
            currentUser.Data!.AuthUserKey,
            previousStatus);

        return new ServiceResult(ServiceResultType.Success);
    }

    public async Task<ServiceResult> DeleteOrderAsync(int id)
    {
        var order = await _context.Orders.FindAsync(id);
        if (order == null)
            return new ServiceResult(ServiceResultType.NotFound);

        _context.Orders.Remove(order);
        await _context.SaveChangesAsync();
        return new ServiceResult(ServiceResultType.Success);
    }
}
