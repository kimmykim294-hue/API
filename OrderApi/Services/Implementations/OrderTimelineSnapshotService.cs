using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Interfaces;
using System.Text.Json;

namespace OrderApi.Services.Implementations;

public class OrderTimelineSnapshotService : IOrderTimelineSnapshotService
{
    private const int RefreshChunkSize = 25;
    private readonly AppDbContext _context;

    public OrderTimelineSnapshotService(AppDbContext context)
    {
        _context = context;
    }

    public async Task RefreshOrderTimelineSnapshotAsync(int orderId, CancellationToken cancellationToken = default)
    {
        await RefreshOrderTimelineSnapshotsAsync(new[] { orderId }, cancellationToken);
    }

    public async Task RefreshOrderTimelineSnapshotsAsync(IEnumerable<int> orderIds, CancellationToken cancellationToken = default)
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

            var existingSnapshots = await _context.OrderTimelineSnapshots
                .Where(x => chunkOrderIds.Contains(x.OrderId))
                .ToDictionaryAsync(x => x.OrderId, cancellationToken);

            var preparingLogs = await _context.OrderStepLogs
                .AsNoTracking()
                .Where(x =>
                    chunkOrderIds.Contains(x.OrderId) &&
                    x.StepName == OrderStatusMapper.ToDb(OrderStatus.PREPARING) &&
                    x.StepAt.HasValue)
                .OrderBy(x => x.StepAt)
                .ThenBy(x => x.Id)
                .Select(x => new PreparingLogProjection(
                    x.OrderId,
                    x.StepAt,
                    x.ActionByName))
                .ToListAsync(cancellationToken);

            var preparingLogByOrderId = preparingLogs
                .GroupBy(x => x.OrderId)
                .ToDictionary(x => x.Key, x => x.First());

            var cancelLogs = await _context.OrderStepLogs
                .AsNoTracking()
                .Where(x =>
                    chunkOrderIds.Contains(x.OrderId) &&
                    x.StepName == OrderStatusMapper.ToDb(OrderStatus.CANCEL) &&
                    x.StepAt.HasValue)
                .OrderByDescending(x => x.StepAt)
                .ThenByDescending(x => x.Id)
                .Select(x => new CancelLogProjection(
                    x.OrderId,
                    x.StepAt,
                    x.ActionByName,
                    x.CancelReason))
                .ToListAsync(cancellationToken);

            var cancelLogByOrderId = cancelLogs
                .GroupBy(x => x.OrderId)
                .ToDictionary(x => x.Key, x => x.First());

            var subOrderCancelLogs = await _context.OrderSubOrders
                .AsNoTracking()
                .Where(x =>
                    chunkOrderIds.Contains(x.OrderId) &&
                    x.CurrentStatus == OrderStatusMapper.ToDb(OrderStatus.CANCEL) &&
                    (x.CancelAt.HasValue ||
                     !string.IsNullOrWhiteSpace(x.CancelByName) ||
                     !string.IsNullOrWhiteSpace(x.CancelReason)))
                .Select(x => new SubOrderCancelLogProjection(
                    x.OrderId,
                    x.CancelAt,
                    x.CancelByName,
                    x.CancelReason,
                    x.Id))
                .ToListAsync(cancellationToken);

            var subOrderCancelLogByOrderId = subOrderCancelLogs
                .GroupBy(x => x.OrderId)
                .ToDictionary(
                    x => x.Key,
                    x => x.OrderByDescending(r => r.CancelAt ?? DateTime.MinValue)
                        .ThenByDescending(r => r.SubOrderId)
                        .First());

            var completeLogs = await _context.OrderStepLogs
                .AsNoTracking()
                .Where(x =>
                    chunkOrderIds.Contains(x.OrderId) &&
                    x.StepName == OrderStatusMapper.ToDb(OrderStatus.COMPLETE) &&
                    x.StepAt.HasValue)
                .OrderByDescending(x => x.StepAt)
                .ThenByDescending(x => x.Id)
                .Select(x => new CompleteLogProjection(
                    x.OrderId,
                    x.StepAt,
                    x.ActionByAuthUserKey,
                    x.ActionByName))
                .ToListAsync(cancellationToken);

            var completeLogByOrderId = completeLogs
                .GroupBy(x => x.OrderId)
                .ToDictionary(x => x.Key, x => x.First());

            var shipmentLogs = await _context.OrderStepLogs
                .AsNoTracking()
                .Where(x =>
                    chunkOrderIds.Contains(x.OrderId) &&
                    x.StepName == OrderStatusMapper.ToDb(OrderStatus.SHIPMENT) &&
                    x.StepAt.HasValue)
                .OrderBy(x => x.StepAt)
                .ThenBy(x => x.Id)
                .Select(x => new ShipmentLogProjection(
                    x.OrderId,
                    x.StepAt))
                .ToListAsync(cancellationToken);

            var shipmentLogByOrderId = shipmentLogs
                .GroupBy(x => x.OrderId)
                .ToDictionary(x => x.Key, x => x.First());

            var shipmentRows = await _context.OrderSubItemPrepareLots
                .AsNoTracking()
                .Where(x =>
                    x.OrderSubItem != null &&
                    x.OrderSubItem.OrderSubOrder != null &&
                    chunkOrderIds.Contains(x.OrderSubItem.OrderSubOrder.OrderId))
                .Where(x => !string.IsNullOrWhiteSpace(x.ShipmentId))
                .Select(x => new ShipmentTimelineProjection(
                    x.Id,
                    x.OrderSubItemId,
                    x.OrderSubItem!.OrderSubOrder!.OrderId,
                    x.ShipmentId,
                    x.Status ?? string.Empty,
                    x.ShipmentAt,
                    x.ReceivedAt))
                .ToListAsync(cancellationToken);

            var shipmentRowsByOrderId = shipmentRows
                .GroupBy(x => x.OrderId)
                .ToDictionary(x => x.Key, x => x.ToList());

            var roundsByOrderId = shipmentRowsByOrderId
                .ToDictionary(
                    x => x.Key,
                    x => x.Value
                        .GroupBy(GetRoundKey)
                        .Select(BuildRoundSummary)
                        .OrderBy(r => r.DispatchAt ?? DateTime.MaxValue)
                        .ThenBy(r => r.RoundKey)
                        .ToList());

            var shipmentAtByOrderId = shipmentRowsByOrderId
                .Where(x => x.Value.Any(row => row.DispatchAt.HasValue))
                .ToDictionary(
                    x => x.Key,
                    x => x.Value
                        .Where(row => row.DispatchAt.HasValue)
                        .Select(row => row.DispatchAt)
                        .OrderBy(r => r)
                        .FirstOrDefault());

            var now = DateTime.UtcNow;
            foreach (var orderId in chunkOrderIds)
            {
                if (!existingSnapshots.TryGetValue(orderId, out var snapshot))
                {
                    snapshot = new OrderTimelineSnapshot
                    {
                        OrderId = orderId
                    };
                    _context.OrderTimelineSnapshots.Add(snapshot);
                    existingSnapshots[orderId] = snapshot;
                }

                if (preparingLogByOrderId.TryGetValue(orderId, out var preparingLog))
                {
                    snapshot.PreparingAt = preparingLog.StepAt;
                    snapshot.PreparingByName = preparingLog.ActionByName?.Trim() ?? string.Empty;
                }
                else
                {
                    snapshot.PreparingAt = null;
                    snapshot.PreparingByName = string.Empty;
                }

                if (cancelLogByOrderId.TryGetValue(orderId, out var cancelLog))
                {
                    snapshot.CancelAt = cancelLog.StepAt;
                    snapshot.CancelByName = cancelLog.ActionByName?.Trim() ?? string.Empty;
                    snapshot.CancelReason = cancelLog.CancelReason?.Trim() ?? string.Empty;
                }
                else if (subOrderCancelLogByOrderId.TryGetValue(orderId, out var subOrderCancelLog))
                {
                    snapshot.CancelAt = subOrderCancelLog.CancelAt;
                    snapshot.CancelByName = subOrderCancelLog.CancelByName?.Trim() ?? string.Empty;
                    snapshot.CancelReason = subOrderCancelLog.CancelReason?.Trim() ?? string.Empty;
                }
                else
                {
                    snapshot.CancelAt = null;
                    snapshot.CancelByName = string.Empty;
                    snapshot.CancelReason = string.Empty;
                }

                if (completeLogByOrderId.TryGetValue(orderId, out var completeLog))
                {
                    snapshot.CompleteAt = completeLog.StepAt;
                    snapshot.CompleteByAuthUserKey = completeLog.ActionByAuthUserKey?.Trim() ?? string.Empty;
                    snapshot.CompleteByName = completeLog.ActionByName?.Trim() ?? string.Empty;
                }
                else
                {
                    snapshot.CompleteAt = null;
                    snapshot.CompleteByAuthUserKey = string.Empty;
                    snapshot.CompleteByName = string.Empty;
                }

                if (roundsByOrderId.TryGetValue(orderId, out var rounds) && rounds.Count > 0)
                {
                    shipmentAtByOrderId.TryGetValue(orderId, out var shipmentAt);
                    snapshot.ShipmentAt = shipmentAt ?? shipmentLogByOrderId.GetValueOrDefault(orderId)?.StepAt;
                    snapshot.ShipmentRoundCount = rounds.Count;
                    snapshot.CompleteRoundCount = rounds.Count(x => x.CompleteAt.HasValue);
                    snapshot.ShipmentRoundsJson = JsonSerializer.Serialize(
                        rounds.Select((x, index) => new OrderShipmentRoundDto
                        {
                            RoundNo = index + 1,
                            ShipmentAt = x.DispatchAt,
                            CompleteAt = x.CompleteAt
                        }).ToList());
                }
                else
                {
                    snapshot.ShipmentAt = shipmentLogByOrderId.GetValueOrDefault(orderId)?.StepAt;
                    snapshot.ShipmentRoundCount = 0;
                    snapshot.CompleteRoundCount = 0;
                    snapshot.ShipmentRoundsJson = "[]";
                }

                snapshot.UpdatedAt = now;
            }

            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    private static string GetRoundKey(ShipmentTimelineProjection row)
    {
        if (!string.IsNullOrWhiteSpace(row.ShipmentId))
        {
            return $"S:{row.ShipmentId.Trim().ToUpperInvariant()}";
        }

        return $"R:{row.Id}";
    }

    private static ShipmentRoundSummary BuildRoundSummary(IGrouping<string, ShipmentTimelineProjection> roundRows)
    {
        var dispatchAt = roundRows
            .Where(x => x.DispatchAt.HasValue)
            .Select(x => x.DispatchAt)
            .OrderBy(x => x)
            .FirstOrDefault();

        var completeAt = roundRows
            .Where(x =>
                x.ReceivedAt.HasValue &&
                !string.Equals(x.Status, PrepareLotStatus.Reject, StringComparison.OrdinalIgnoreCase))
            .Select(x => x.ReceivedAt)
            .OrderByDescending(x => x)
            .FirstOrDefault();

        return new ShipmentRoundSummary(roundRows.Key, dispatchAt, completeAt);
    }

    private sealed record PreparingLogProjection(
        int OrderId,
        DateTime? StepAt,
        string? ActionByName);

    private sealed record SubOrderCancelLogProjection(
        int OrderId,
        DateTime? CancelAt,
        string? CancelByName,
        string? CancelReason,
        int SubOrderId);

    private sealed record CancelLogProjection(
        int OrderId,
        DateTime? StepAt,
        string? ActionByName,
        string? CancelReason);

    private sealed record CompleteLogProjection(
        int OrderId,
        DateTime? StepAt,
        string? ActionByAuthUserKey,
        string? ActionByName);

    private sealed record ShipmentLogProjection(
        int OrderId,
        DateTime? StepAt);

    private sealed record ShipmentTimelineProjection(
        int Id,
        int OrderSubItemId,
        int OrderId,
        string? ShipmentId,
        string Status,
        DateTime? DispatchAt,
        DateTime? ReceivedAt);

    private sealed record ShipmentRoundSummary(
        string RoundKey,
        DateTime? DispatchAt,
        DateTime? CompleteAt);
}
