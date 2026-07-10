using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using OrderApi.Dtos;
using OrderApi.Data;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class OrderReadModelRefreshService : IOrderReadModelRefreshService
{
    private const int RefreshChunkSize = 25;
    private readonly AppDbContext _context;
    private readonly IOrderTimelineSnapshotService _orderTimelineSnapshotService;

    public OrderReadModelRefreshService(
        AppDbContext context,
        IOrderTimelineSnapshotService orderTimelineSnapshotService)
    {
        _context = context;
        _orderTimelineSnapshotService = orderTimelineSnapshotService;
    }

    public async Task RefreshOrderReadModelAsync(int orderId, CancellationToken cancellationToken = default)
    {
        await RefreshOrderReadModelsAsync(new[] { orderId }, cancellationToken);
    }

    public async Task RefreshOrderSummaryAsync(int orderId, CancellationToken cancellationToken = default)
    {
        await RefreshOrderSummarySnapshotsAsync(new[] { orderId }, cancellationToken);
    }

    public async Task RefreshOrderReadModelsAsync(IEnumerable<int> orderIds, CancellationToken cancellationToken = default)
    {
        var normalizedOrderIds = orderIds
            .Where(x => x > 0)
            .Distinct()
            .ToList();

        if (normalizedOrderIds.Count == 0)
        {
            return;
        }

        foreach (var chunk in normalizedOrderIds.Chunk(RefreshChunkSize))
        {
            var chunkOrderIds = chunk.ToList();
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            try
            {
                await _orderTimelineSnapshotService.RefreshOrderTimelineSnapshotsAsync(chunkOrderIds, cancellationToken);
                await RefreshOrderSearchSnapshotsAsync(chunkOrderIds, cancellationToken);
                await RefreshOrderSummarySnapshotsAsync(chunkOrderIds, cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }
    }

    private async Task RefreshOrderSummarySnapshotsAsync(IReadOnlyCollection<int> orderIds, CancellationToken cancellationToken)
    {
        var orderIdList = orderIds.ToList();

        var existingSnapshots = await _context.OrderSummarySnapshots
            .Where(x => orderIdList.Contains(x.OrderId))
            .ToDictionaryAsync(x => x.OrderId, cancellationToken);

        var orderProjections = await _context.Orders
            .AsNoTracking()
            .Where(x => orderIdList.Contains(x.Id))
            .Select(x => new OrderSummaryProjection(
                x.Id,
                x.OrderNo,
                x.WONo,
                x.Model,
                x.OrderType,
                x.CurrentStatus,
                x.CreatedAt,
                x.CreatedByAuthUserKey,
                x.CreatedByName,
                x.Line,
                x.IdDropoffStation,
                x.DropoffStation,
                x.Station,
                x.TmsOrderNo,
                x.TimeToUse,
                x.TimelineSnapshot != null ? x.TimelineSnapshot.PreparingAt : null,
                x.TimelineSnapshot != null ? x.TimelineSnapshot.PreparingByName : null,
                x.TimelineSnapshot != null ? x.TimelineSnapshot.CancelAt : null,
                x.TimelineSnapshot != null ? x.TimelineSnapshot.CancelByName : null,
                x.TimelineSnapshot != null ? x.TimelineSnapshot.CancelReason : null,
                x.TimelineSnapshot != null ? x.TimelineSnapshot.ShipmentAt : null,
                x.TimelineSnapshot != null ? x.TimelineSnapshot.CompleteAt : null,
                x.TimelineSnapshot != null ? x.TimelineSnapshot.CompleteByAuthUserKey : null,
                x.TimelineSnapshot != null ? x.TimelineSnapshot.CompleteByName : null,
                x.TimelineSnapshot != null ? x.TimelineSnapshot.ShipmentRoundCount : 0,
                x.TimelineSnapshot != null ? x.TimelineSnapshot.CompleteRoundCount : 0,
                x.TimelineSnapshot != null ? x.TimelineSnapshot.ShipmentRoundsJson : "[]",
                x.SearchSnapshot != null ? x.SearchSnapshot.SearchText : string.Empty))
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var order in orderProjections)
        {
            if (!existingSnapshots.TryGetValue(order.OrderId, out var snapshot))
            {
                snapshot = new OrderSummarySnapshot
                {
                    OrderId = order.OrderId
                };
                _context.OrderSummarySnapshots.Add(snapshot);
                existingSnapshots[order.OrderId] = snapshot;
            }

            snapshot.CurrentStatus = order.CurrentStatus;
            snapshot.CreatedAt = order.CreatedAt;
            snapshot.CreatedByAuthUserKey = order.CreatedByAuthUserKey;
            snapshot.OrderNo = order.OrderNo;
            snapshot.WONo = order.WONo;
            snapshot.Model = order.Model;
            snapshot.OrderType = OrderApi.Domain.OrderType.Normalize(order.OrderType);
            snapshot.CreatedByName = order.CreatedByName;
            snapshot.Line = order.Line;
            snapshot.IdDropoffStation = order.IdDropoffStation;
            snapshot.DropoffStation = order.DropoffStation;
            snapshot.Station = order.Station;
            snapshot.TmsDispatchRef = string.IsNullOrWhiteSpace(order.TmsOrderNo) ? null : order.TmsOrderNo;
            snapshot.TimeToUse = order.TimeToUse;
            snapshot.PreparingAt = order.PreparingAt;
            snapshot.PreparingByName = string.IsNullOrWhiteSpace(order.PreparingByName) ? null : order.PreparingByName;
            snapshot.CancelAt = order.CancelAt;
            snapshot.CancelByName = string.IsNullOrWhiteSpace(order.CancelByName) ? null : order.CancelByName;
            snapshot.CancelReason = string.IsNullOrWhiteSpace(order.CancelReason) ? null : order.CancelReason;
            snapshot.ShipmentAt = order.ShipmentAt;
            snapshot.CompleteAt = order.CompleteAt;
            snapshot.CompleteByAuthUserKey = string.IsNullOrWhiteSpace(order.CompleteByAuthUserKey) ? string.Empty : order.CompleteByAuthUserKey;
            snapshot.CompleteByName = string.IsNullOrWhiteSpace(order.CompleteByName) ? null : order.CompleteByName;
            snapshot.ShipmentRoundCount = order.ShipmentRoundCount;
            snapshot.CompleteRoundCount = order.CompleteRoundCount;
            snapshot.ShipmentRoundsJson = string.IsNullOrWhiteSpace(order.ShipmentRoundsJson) ? "[]" : order.ShipmentRoundsJson;
            snapshot.SearchText = string.IsNullOrWhiteSpace(order.SearchText) ? string.Empty : order.SearchText;
            snapshot.UpdatedAt = now;
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task RefreshOrderSearchSnapshotsAsync(IReadOnlyCollection<int> orderIds, CancellationToken cancellationToken)
    {
        var orderIdList = orderIds.ToList();

        var existingSnapshots = await _context.OrderSearchSnapshots
            .Where(x => orderIdList.Contains(x.OrderId))
            .ToDictionaryAsync(x => x.OrderId, cancellationToken);

        var orderProjections = await _context.Orders
            .AsNoTracking()
            .Where(x => orderIdList.Contains(x.Id))
            .Select(x => new OrderSearchProjection(
                x.Id,
                x.OrderNo,
                x.WONo,
                x.OrderType,
                x.Line,
                x.Model,
                x.IdDropoffStation,
                x.DropoffStation,
                x.Station,
                x.CreatedByName,
                x.CurrentStatus,
                x.TmsOrderNo,
                x.TimeToUse,
                x.CreatedAt))
            .ToListAsync(cancellationToken);

        var orderItemProjections = await _context.OrderItems
            .AsNoTracking()
            .Where(x => orderIdList.Contains(x.OrderId))
            .Select(x => new OrderItemSearchProjection(
                x.Id,
                x.OrderId,
                x.MaterialNo,
                x.MaterialDes))
            .ToListAsync(cancellationToken);

        var orderSubItemProjections = await _context.OrderSubItems
            .AsNoTracking()
            .Where(x => x.OrderSubOrder != null && orderIdList.Contains(x.OrderSubOrder.OrderId))
            .Select(x => new OrderSubItemSearchProjection(
                x.Id,
                x.OrderSubOrder!.OrderId,
                x.MaterialNo,
                x.MaterialDes,
                x.PrepareReason,
                x.PickupLocation,
                x.OrderSubOrder!.LocationType))
            .ToListAsync(cancellationToken);

        var orderSubItemIds = orderSubItemProjections
            .Select(x => x.OrderSubItemId)
            .Distinct()
            .ToList();

        var prepareLotProjections = await _context.OrderSubItemPrepareLots
            .AsNoTracking()
            .Where(x => orderSubItemIds.Contains(x.OrderSubItemId))
            .Select(x => new PrepareLotSearchProjection(
                x.OrderSubItemId,
                x.LotNo,
                x.Location,
                x.ShipmentId,
                x.DeliveryBy,
                x.Status,
                x.ReceivedAt,
                x.RejectReason))
            .ToListAsync(cancellationToken);

        var orderItemsByOrderId = orderItemProjections
            .GroupBy(x => x.OrderId)
            .ToDictionary(x => x.Key, x => x.ToList());

        var orderSubItemsByOrderId = orderSubItemProjections
            .GroupBy(x => x.OrderId)
            .ToDictionary(x => x.Key, x => x.ToList());

        var orderSubItemOrderIds = orderSubItemProjections
            .ToDictionary(x => x.OrderSubItemId, x => x.OrderId);

        var prepareLotsByOrderId = prepareLotProjections
            .GroupBy(x => orderSubItemOrderIds.GetValueOrDefault(x.OrderSubItemId))
            .ToDictionary(x => x.Key, x => x.ToList());

        var now = DateTime.UtcNow;
        foreach (var order in orderProjections)
        {
            if (!existingSnapshots.TryGetValue(order.Id, out var snapshot))
            {
                snapshot = new OrderSearchSnapshot
                {
                    OrderId = order.Id
                };
                _context.OrderSearchSnapshots.Add(snapshot);
                existingSnapshots[order.Id] = snapshot;
            }

            var searchableParts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AddSearchablePart(searchableParts, order.Id.ToString());
            AddSearchablePart(searchableParts, order.IdDropoffStation?.ToString());
            AddSearchablePart(searchableParts, order.OrderNo);
            AddSearchablePart(searchableParts, order.WONo);
            AddSearchablePart(searchableParts, order.OrderType);
            AddSearchablePart(searchableParts, order.Line);
            AddSearchablePart(searchableParts, order.Model);
            AddSearchablePart(searchableParts, order.DropoffStation);
            AddSearchablePart(searchableParts, order.Station);
            AddSearchablePart(searchableParts, order.CreatedByName);
            AddSearchablePart(searchableParts, order.CurrentStatus);
            AddSearchablePart(searchableParts, order.TmsOrderNo);
            AddSearchablePart(searchableParts, order.TimeToUse?.ToString("yyyy-MM-dd"));
            AddSearchablePart(searchableParts, order.CreatedAt.ToString("yyyy-MM-dd"));

            if (orderItemsByOrderId.TryGetValue(order.Id, out var orderItems))
            {
                foreach (var orderItem in orderItems)
                {
                    AddSearchablePart(searchableParts, orderItem.MaterialNo);
                    AddSearchablePart(searchableParts, orderItem.MaterialDes);
                }
            }

            if (orderSubItemsByOrderId.TryGetValue(order.Id, out var orderSubItems))
            {
                foreach (var subItem in orderSubItems)
                {
                    AddSearchablePart(searchableParts, subItem.MaterialNo);
                    AddSearchablePart(searchableParts, subItem.MaterialDes);
                    AddSearchablePart(searchableParts, subItem.PrepareReason);
                    AddSearchablePart(searchableParts, subItem.PickupLocation);
                    AddSearchablePart(searchableParts, subItem.LocationType);
                    AddSearchablePart(searchableParts, LocationTypeMapper.ToPermissionKey(subItem.LocationType));
                }
            }

            if (prepareLotsByOrderId.TryGetValue(order.Id, out var prepareLots))
            {
                foreach (var prepareLot in prepareLots)
                {
                    AddSearchablePart(searchableParts, prepareLot.LotNo);
                    AddSearchablePart(searchableParts, prepareLot.Location);
                    AddSearchablePart(searchableParts, prepareLot.ShipmentId);
                    AddSearchablePart(searchableParts, prepareLot.DeliveryBy);
                    AddSearchablePart(searchableParts, prepareLot.Status);
                    AddSearchablePart(searchableParts, prepareLot.ReceivedAt?.ToString("yyyy-MM-dd"));
                    AddSearchablePart(searchableParts, prepareLot.RejectReason);
                }
            }

            snapshot.SearchText = string.Join(' ', searchableParts);
            snapshot.UpdatedAt = now;
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private static void AddSearchablePart(ISet<string> parts, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return;
        }

        var trimmed = value.Trim();
        if (trimmed.Length == 0)
        {
            return;
        }

        parts.Add(trimmed);
    }

    private sealed record OrderSearchProjection(
        int Id,
        string OrderNo,
        string WONo,
        string OrderType,
        string Line,
        string Model,
        int? IdDropoffStation,
        string DropoffStation,
        string Station,
        string CreatedByName,
        string CurrentStatus,
        string? TmsOrderNo,
        DateTime? TimeToUse,
        DateTime CreatedAt);

    private sealed record OrderItemSearchProjection(
        int OrderItemId,
        int OrderId,
        string MaterialNo,
        string MaterialDes);

    private sealed record OrderSubItemSearchProjection(
        int OrderSubItemId,
        int OrderId,
        string MaterialNo,
        string MaterialDes,
        string PrepareReason,
        string? PickupLocation,
        string? LocationType);

    private sealed record PrepareLotSearchProjection(
        int OrderSubItemId,
        string LotNo,
        string? Location,
        string? ShipmentId,
        string? DeliveryBy,
        string? Status,
        DateTime? ReceivedAt,
        string? RejectReason);

    private sealed record OrderSummaryProjection(
        int OrderId,
        string OrderNo,
        string WONo,
        string Model,
        string OrderType,
        string CurrentStatus,
        DateTime CreatedAt,
        string CreatedByAuthUserKey,
        string CreatedByName,
        string Line,
        int? IdDropoffStation,
        string DropoffStation,
        string Station,
        string? TmsOrderNo,
        DateTime? TimeToUse,
        DateTime? PreparingAt,
        string? PreparingByName,
        DateTime? CancelAt,
        string? CancelByName,
        string? CancelReason,
        DateTime? ShipmentAt,
        DateTime? CompleteAt,
        string? CompleteByAuthUserKey,
        string? CompleteByName,
        int ShipmentRoundCount,
        int CompleteRoundCount,
        string ShipmentRoundsJson,
        string SearchText);

}
