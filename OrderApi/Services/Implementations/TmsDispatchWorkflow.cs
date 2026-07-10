using OrderApi.Dtos;
using OrderApi.Domain;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class TmsDispatchWorkflow : ITmsDispatchWorkflow
{
    private readonly ITmsDispatchClient _tmsDispatchClient;
    private readonly ILogger<TmsDispatchWorkflow> _logger;

    public TmsDispatchWorkflow(
        ITmsDispatchClient tmsDispatchClient,
        ILogger<TmsDispatchWorkflow> logger)
    {
        _tmsDispatchClient = tmsDispatchClient;
        _logger = logger;
    }

    public async Task<ServiceResult<TmsDispatchSyncResponseDto>> DispatchAsync(
        OrderSubOrder subOrder,
        CancellationToken cancellationToken = default)
    {
        var result = await _tmsDispatchClient.CreatePreparingDispatchAsync(subOrder, cancellationToken);
        if (!result.IsSuccess || result.Data == null)
        {
            return result;
        }

        var lotStatusResult = ApplyInitialTmsLotStatuses(subOrder, result.Data);
        if (!lotStatusResult.IsSuccess)
        {
            return new ServiceResult<TmsDispatchSyncResponseDto>(
                ServiceResultType.ValidationError,
                ErrorMessage: lotStatusResult.ErrorMessage);
        }

        return result;
    }

    private ServiceResult ApplyInitialTmsLotStatuses(
        OrderSubOrder subOrder,
        TmsDispatchSyncResponseDto tmsResponse)
    {
        var prepareLots = subOrder.SubItems
            .SelectMany(x => x.PrepareLots)
            .Where(x => !string.IsNullOrWhiteSpace(x.LotNo))
            .ToList();

        if (prepareLots.Count == 0)
        {
            return new ServiceResult(
                ServiceResultType.ValidationError,
                "TMS initial lot status sync requires prepared lots.");
        }

        var tmsItemsByLotNo = tmsResponse.Items
            .Where(x => !string.IsNullOrWhiteSpace(x.ItemId))
            .GroupBy(x => x.ItemId.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var shipmentAt = DateTime.UtcNow;
        foreach (var lot in prepareLots)
        {
            if (!tmsItemsByLotNo.TryGetValue(lot.LotNo.Trim(), out var tmsItem))
            {
                _logger.LogWarning(
                    "TMS response did not include status for prepared lot. SubOrderId={SubOrderId} LotNo={LotNo}",
                    subOrder.Id,
                    lot.LotNo.Trim());
                return new ServiceResult(
                    ServiceResultType.ValidationError,
                    $"TMS response did not include status for lot {lot.LotNo.Trim()}.");
            }

            var status = NormalizeTmsLotStatus(tmsItem.Status);
            if (string.IsNullOrWhiteSpace(status))
            {
                _logger.LogWarning(
                    "TMS response included unsupported lot status. SubOrderId={SubOrderId} LotNo={LotNo} TmsStatus={TmsStatus}",
                    subOrder.Id,
                    lot.LotNo.Trim(),
                    tmsItem.Status);
                return new ServiceResult(
                    ServiceResultType.ValidationError,
                    $"TMS response returned unsupported status '{tmsItem.Status}' for lot {lot.LotNo.Trim()}.");
            }

            lot.Status = status;
            if (!string.IsNullOrWhiteSpace(tmsItem.TripId))
            {
                lot.ShipmentId = tmsItem.TripId;
            }

            if (string.Equals(status, PrepareLotStatus.Picked, StringComparison.OrdinalIgnoreCase))
            {
                lot.ShipmentAt ??= shipmentAt;
                var parentSubOrder = lot.OrderSubItem?.OrderSubOrder;
                if (parentSubOrder != null && !parentSubOrder.ShipmentAt.HasValue)
                {
                    parentSubOrder.ShipmentAt = lot.ShipmentAt ?? shipmentAt;
                }
            }
        }

        return new ServiceResult(ServiceResultType.Success);
    }

    private static string? NormalizeTmsLotStatus(string? value)
    {
        var normalized = PrepareLotStatus.Normalize(value);
        return normalized is PrepareLotStatus.Pending
            or PrepareLotStatus.Picked
            or PrepareLotStatus.Arrived
            or PrepareLotStatus.Delivered
            or PrepareLotStatus.Reject
            or PrepareLotStatus.Cancel
            or PrepareLotStatus.Failed
            ? normalized
            : null;
    }
}
