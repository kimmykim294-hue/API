using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using OrderApi.Services.Common;
using OrderApi.Services.External.Warehouse;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class WarehouseStockService : IWarehouseStockService
{
    private readonly IWarehouseApiClient _warehouseApiClient;
    private readonly WarehouseApiOptions _warehouseApiOptions;
    private readonly ILogger<WarehouseStockService> _logger;

    public WarehouseStockService(
        IWarehouseApiClient warehouseApiClient,
        IOptions<WarehouseApiOptions> warehouseApiOptions,
        ILogger<WarehouseStockService> logger)
    {
        _warehouseApiClient = warehouseApiClient;
        _warehouseApiOptions = warehouseApiOptions.Value;
        _logger = logger;
    }

    public async Task<ServiceResult<string>> GetLineByWorkOrderNoAsync(
        string workOrderNo,
        CancellationToken cancellationToken = default)
    {
        var normalizedWoNo = workOrderNo.Trim();
        if (string.IsNullOrWhiteSpace(normalizedWoNo))
        {
            return new ServiceResult<string>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Work order number is required.");
        }

        if (string.IsNullOrWhiteSpace(_warehouseApiOptions.MasterWorkOrdersEndpoint))
        {
            return new ServiceResult<string>(
                ServiceResultType.ValidationError,
                ErrorMessage: "WarehouseApi:MasterWorkOrdersEndpoint is not configured.");
        }

        var pageSize = _warehouseApiOptions.MasterWorkOrdersPageSize > 0
            ? _warehouseApiOptions.MasterWorkOrdersPageSize
            : 100;

        var pageResult = await _warehouseApiClient.GetMasterWorkOrdersPageAsync(
            normalizedWoNo,
            page: 1,
            pageSize: pageSize,
            cancellationToken);

        if (!pageResult.IsSuccess || pageResult.Data == null)
        {
            return new ServiceResult<string>(
                ServiceResultType.ValidationError,
                ErrorMessage: pageResult.ErrorMessage);
        }

        var workOrder = pageResult.Data.Data?
            .FirstOrDefault(x => string.Equals(x.MoNumber?.Trim(), normalizedWoNo, StringComparison.OrdinalIgnoreCase));

        if (workOrder == null || string.IsNullOrWhiteSpace(workOrder.LineName))
        {
            return new ServiceResult<string>(
                ServiceResultType.ValidationError,
                ErrorMessage: $"Line was not found for WO number '{normalizedWoNo}'.");
        }

        return new ServiceResult<string>(ServiceResultType.Success, workOrder.LineName.Trim());
    }

    public async Task<ServiceResult<Dictionary<string, WarehouseStockQuantity>>> GetOnHandByWorkOrderAndPartNosAsync(
        string workOrderNo,
        IEnumerable<string> partNos,
        CancellationToken cancellationToken = default)
    {
        return await GetOnHandByWorkOrderAndPartNosAsync(
            workOrderNo,
            partNos,
            locationType: null,
            cancellationToken);
    }

    public async Task<ServiceResult<Dictionary<string, WarehouseStockQuantity>>> GetOnHandByWorkOrderAndPartNosAsync(
        string workOrderNo,
        IEnumerable<string> partNos,
        string? locationType,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(_warehouseApiOptions.GetStockSummaryEndpoint))
        {
            return await GetStockSummaryByWorkOrderPostAsync(
                workOrderNo,
                partNos,
                locationType,
                useDefaultLocationType: true,
                cancellationToken);
        }

        return await GetOnHandByWorkOrderLotsAndPartNosAsync(workOrderNo, partNos, cancellationToken);
    }

    public async Task<ServiceResult<Dictionary<string, WarehouseStockQuantity>>> GetOnHandByWorkOrderAndPartNosForAllLocationTypesAsync(
        string workOrderNo,
        IEnumerable<string> partNos,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(_warehouseApiOptions.GetStockSummaryEndpoint))
        {
            return await GetStockSummaryByWorkOrderPostAsync(
                workOrderNo,
                partNos,
                locationType: null,
                useDefaultLocationType: false,
                cancellationToken);
        }

        return await GetOnHandByWorkOrderLotsAndPartNosAsync(workOrderNo, partNos, cancellationToken);
    }

    private async Task<ServiceResult<Dictionary<string, WarehouseStockQuantity>>> GetOnHandByWorkOrderLotsAndPartNosAsync(
        string workOrderNo,
        IEnumerable<string> partNos,
        CancellationToken cancellationToken)
    {
        var allItems = new List<WarehouseLotApiItem>();
        var currentPage = 1;
        var totalPages = 1;

        do
        {
            var pageResult = await _warehouseApiClient.GetWorkOrderLotsPageAsync(workOrderNo, currentPage, cancellationToken);
            if (!pageResult.IsSuccess || pageResult.Data == null)
            {
                return new ServiceResult<Dictionary<string, WarehouseStockQuantity>>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: pageResult.ErrorMessage);
            }

            if (pageResult.Data.Data != null && pageResult.Data.Data.Count > 0)
            {
                allItems.AddRange(pageResult.Data.Data);
            }

            totalPages = pageResult.Data.TotalPages > 0 ? pageResult.Data.TotalPages : 1;
            currentPage++;
        } while (currentPage <= totalPages);

        var targetParts = partNos
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var map = allItems
            .Where(x => !string.IsNullOrWhiteSpace(x.GetPartNo()))
            .Where(x => string.IsNullOrWhiteSpace(x.WorkOrder) ||
                        string.Equals(x.WorkOrder, workOrderNo, StringComparison.OrdinalIgnoreCase))
            .Where(x => targetParts.Contains(x.GetPartNo()!))
            .GroupBy(x => x.GetPartNo()!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => new WarehouseStockQuantity
                {
                    OnHandQty = g.Sum(x => x.GetOnHandQty()),
                    ReservedQty = g.Sum(x => x.GetReservedQty()),
                    ConsumedQty = g.Sum(x => x.GetConsumedQty()),
                    AvailableQty = g.Sum(x => x.GetAvailableQty()),
                    LotCount = g.Sum(x => x.GetLotCount()) > 0
                        ? g.Sum(x => x.GetLotCount())
                        : g.Select(x => x.LotNo).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                    LotDetails = MergeLotDetails(g)
                },
                StringComparer.OrdinalIgnoreCase);

        return new ServiceResult<Dictionary<string, WarehouseStockQuantity>>(ServiceResultType.Success, map);
    }

    private async Task<ServiceResult<Dictionary<string, WarehouseStockQuantity>>> GetStockSummaryByWorkOrderPostAsync(
        string workOrderNo,
        IEnumerable<string> partNos,
        string? locationType,
        bool useDefaultLocationType,
        CancellationToken cancellationToken)
    {
        var normalizedWoNo = workOrderNo.Trim();
        var targetParts = partNos
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(normalizedWoNo) || targetParts.Count == 0)
        {
            return new ServiceResult<Dictionary<string, WarehouseStockQuantity>>(
                ServiceResultType.Success,
                new Dictionary<string, WarehouseStockQuantity>(StringComparer.OrdinalIgnoreCase));
        }

        var normalizedLocationType = string.IsNullOrWhiteSpace(locationType)
            ? useDefaultLocationType
                ? _warehouseApiOptions.GetStockSummaryLocationType
                : null
            : locationType;
        normalizedLocationType = string.IsNullOrWhiteSpace(normalizedLocationType)
            ? useDefaultLocationType
                ? "Warehouse"
                : null
            : normalizedLocationType.Trim();

        var pageResult = await _warehouseApiClient.GetStockSummaryByWorkOrderAsync(
            new WarehouseGetStockSummaryApiRequest
            {
                LocationType = normalizedLocationType,
                WorkOrder = normalizedWoNo
            },
            cancellationToken);

        if (!pageResult.IsSuccess || pageResult.Data == null)
        {
            return new ServiceResult<Dictionary<string, WarehouseStockQuantity>>(
                ServiceResultType.ValidationError,
                ErrorMessage: pageResult.ErrorMessage);
        }

        var map = (pageResult.Data.Data ?? new List<WarehouseLotApiItem>())
            .Where(x => !string.IsNullOrWhiteSpace(x.GetPartNo()))
            .Where(x => string.IsNullOrWhiteSpace(x.WorkOrder) ||
                        string.Equals(x.WorkOrder, normalizedWoNo, StringComparison.OrdinalIgnoreCase))
            .Where(x => targetParts.Contains(x.GetPartNo()!))
            .GroupBy(x => x.GetPartNo()!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => new WarehouseStockQuantity
                {
                    OnHandQty = g.Sum(x => x.GetOnHandQty()),
                    ReservedQty = g.Sum(x => x.GetReservedQty()),
                    ConsumedQty = g.Sum(x => x.GetConsumedQty()),
                    AvailableQty = g.Sum(x => x.GetAvailableQty()),
                    LotCount = g.Sum(x => x.GetLotCount()) > 0
                        ? g.Sum(x => x.GetLotCount())
                        : g.Select(x => x.LotNo).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                    LotDetails = MergeLotDetails(g)
                },
                StringComparer.OrdinalIgnoreCase);

        return new ServiceResult<Dictionary<string, WarehouseStockQuantity>>(ServiceResultType.Success, map);
    }

    public async Task<ServiceResult<Dictionary<string, string>>> GetLotLocationSnapshotsByLotNosAsync(
        IEnumerable<string> lotNos,
        CancellationToken cancellationToken = default)
    {
        var targetLotNos = lotNos
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (targetLotNos.Count == 0)
        {
            return new ServiceResult<Dictionary<string, string>>(
                ServiceResultType.Success,
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
        }

        var maxConcurrency = Math.Clamp(_warehouseApiOptions.StockSummaryMaxConcurrency, 1, 16);
        var map = new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var gate = new SemaphoreSlim(maxConcurrency, maxConcurrency);

        var tasks = targetLotNos.Select(async lotNo =>
        {
            try
            {
                await gate.WaitAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            try
            {
                var lotResult = await _warehouseApiClient.GetLotByLotNoAsync(lotNo, cancellationToken);
                if (!lotResult.IsSuccess || lotResult.Data == null)
                {
                    _logger.LogWarning(
                        "Warehouse lot lookup failed for lotNo {LotNo}: {Error}",
                        lotNo,
                        lotResult.ErrorMessage);
                    return;
                }

                var location = !string.IsNullOrWhiteSpace(lotResult.Data.LocationCode)
                    ? lotResult.Data.LocationCode.Trim()
                    : lotResult.Data.Location?.Trim();
                if (string.IsNullOrWhiteSpace(location))
                {
                    _logger.LogWarning("Warehouse lot lookup returned empty location for lotNo {LotNo}.", lotNo);
                    return;
                }

                map[lotNo] = location;
            }
            finally
            {
                gate.Release();
            }
        }).ToList();

        await Task.WhenAll(tasks);

        return new ServiceResult<Dictionary<string, string>>(
            ServiceResultType.Success,
            map.ToDictionary(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase));
    }

    private static List<WarehouseStockLotDetail> MergeLotDetails(IEnumerable<WarehouseLotApiItem> items)
    {
        return items
            .SelectMany(item => item.GetLotDetails().Select(detail => new WarehouseStockLotDetail
            {
                LotNo = !string.IsNullOrWhiteSpace(detail.LotNo)
                    ? detail.LotNo.Trim()
                    : item.LotNo?.Trim() ?? string.Empty,
                LocationType = !string.IsNullOrWhiteSpace(detail.LocationType)
                    ? detail.LocationType.Trim()
                    : item.LocationType?.Trim() ?? string.Empty,
                LocationCode = !string.IsNullOrWhiteSpace(detail.LocationCode)
                    ? detail.LocationCode.Trim()
                    : item.Location?.Trim() ?? string.Empty,
                OnHandQty = detail.OnHandQty ?? 0m,
                ReservedQty = detail.ReservedQty ?? 0m,
                ConsumedQty = detail.ConsumedQty ?? 0m,
                AvailableQty = detail.AvailableQty ?? 0m
            }))
            .Where(x => !string.IsNullOrWhiteSpace(x.LotNo))
            .GroupBy(x => $"{x.LotNo.Trim().ToUpperInvariant()}|{x.LocationType.Trim().ToUpperInvariant()}|{x.LocationCode.Trim().ToUpperInvariant()}",
                StringComparer.OrdinalIgnoreCase)
            .Select(g => new WarehouseStockLotDetail
            {
                LotNo = g.First().LotNo,
                LocationType = g.First().LocationType,
                LocationCode = g.First().LocationCode,
                OnHandQty = g.Sum(x => x.OnHandQty),
                ReservedQty = g.Sum(x => x.ReservedQty),
                ConsumedQty = g.Sum(x => x.ConsumedQty),
                AvailableQty = g.Sum(x => x.AvailableQty)
            })
            .ToList();
    }

    public async Task<ServiceResult<Dictionary<string, string>>> GetReservationLocationSnapshotsByOrderNoAsync(
        string orderNo,
        CancellationToken cancellationToken = default)
    {
        var normalizedOrderNo = orderNo.Trim();
        if (string.IsNullOrWhiteSpace(normalizedOrderNo))
        {
            return new ServiceResult<Dictionary<string, string>>(
                ServiceResultType.ValidationError,
                ErrorMessage: "OrderNo is required.");
        }

        var reservationResult = await _warehouseApiClient.GetReservationsByLinkOrderNoAsync(
            normalizedOrderNo,
            cancellationToken);

        if (!reservationResult.IsSuccess || reservationResult.Data == null)
        {
            return new ServiceResult<Dictionary<string, string>>(
                ServiceResultType.ValidationError,
                ErrorMessage: reservationResult.ErrorMessage);
        }

        var locationByLotNo = reservationResult.Data
            ?.Where(x => !string.IsNullOrWhiteSpace(x.LotNo))
            .Select(x => new
            {
                LotNo = x.LotNo!.Trim(),
                LocationCode = x.GetResolvedLocationCode()
            })
            .Where(x => !string.IsNullOrWhiteSpace(x.LocationCode))
            .GroupBy(x => x.LotNo, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => g.First().LocationCode!.Trim(),
                StringComparer.OrdinalIgnoreCase)
            ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        return new ServiceResult<Dictionary<string, string>>(
            ServiceResultType.Success,
            locationByLotNo);
    }

    public async Task<ServiceResult<WarehouseReserveResult>> ReserveAsync(
        IEnumerable<WarehouseReserveItem> items,
        string orderNo,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedOrderNo = orderNo.Trim();
        if (string.IsNullOrWhiteSpace(normalizedOrderNo))
        {
            return new ServiceResult<WarehouseReserveResult>(
                ServiceResultType.ValidationError,
                ErrorMessage: "OrderNo is required.");
        }

        var requestItems = items
            .Where(x => !string.IsNullOrWhiteSpace(x.PartNo))
            .Where(x => !string.IsNullOrWhiteSpace(x.WorkOrderNo))
            .Where(x => !string.IsNullOrWhiteSpace(x.LineCode))
            .Where(x => x.Quantity > 0)
            .Select(x => new WarehouseReserveApiRequestItem
            {
                PartNo = x.PartNo.Trim(),
                WorkOrderNo = x.WorkOrderNo.Trim(),
                Quantity = x.Quantity,
                LocationId = x.LocationId,
                LineCode = x.LineCode.Trim(),
                LinkOrderNo = normalizedOrderNo
            })
            .ToList();

        if (requestItems.Count == 0)
        {
            return new ServiceResult<WarehouseReserveResult>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Reserve payload is empty.");
        }

        var reserveResult = await _warehouseApiClient.ReserveAsync(
            new WarehouseReserveApiRequest
            {
                OrderNo = normalizedOrderNo,
                Items = requestItems
            },
            idempotencyKey,
            cancellationToken);

        if (!reserveResult.IsSuccess || reserveResult.Data == null)
        {
            return new ServiceResult<WarehouseReserveResult>(
                ServiceResultType.ValidationError,
                ErrorMessage: reserveResult.ErrorMessage);
        }

        var reservedRows = reserveResult.Data.ReservedItems ?? new List<WarehouseReserveApiResponseItem>();
        if (reservedRows.Count == 0)
        {
            return new ServiceResult<WarehouseReserveResult>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Warehouse reserve API returned empty reserve result.");
        }

        var requestedByPart = requestItems
            .GroupBy(x => x.PartNo, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity), StringComparer.OrdinalIgnoreCase);

        var reservedByPart = reservedRows
            .Where(x => !string.IsNullOrWhiteSpace(x.PartNo))
            .GroupBy(x => x.PartNo!.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.GetReservedQty()), StringComparer.OrdinalIgnoreCase);

        var invalidParts = new List<string>();
        foreach (var requested in requestedByPart)
        {
            var reserved = reservedByPart.TryGetValue(requested.Key, out var qty) ? qty : 0m;
            if (reserved < requested.Value)
            {
                invalidParts.Add($"{requested.Key} requested={requested.Value} reserved={reserved}");
            }
        }

        if (invalidParts.Count > 0)
        {
            return new ServiceResult<WarehouseReserveResult>(
                ServiceResultType.ValidationError,
                ErrorMessage: $"Warehouse reserve is not complete: {string.Join("; ", invalidParts)}");
        }

        return new ServiceResult<WarehouseReserveResult>(
            ServiceResultType.Success,
            new WarehouseReserveResult
            {
                ReservationId = reserveResult.Data.GetReservationId(),
                Message = reserveResult.Data.Message?.Trim() ?? "Reserve successful.",
                ReservedItems = reservedRows.Select(x => new WarehouseReservedItem
                {
                    ReservationId = x.GetReservationId() ?? reserveResult.Data.GetReservationId(),
                    PartNo = x.PartNo?.Trim() ?? string.Empty,
                    LotNo = x.LotNo?.Trim() ?? string.Empty,
                    Reserved = x.GetReservedQty(),
                    FromLocationId = x.FromLocation?.Id,
                    ToLocationId = x.ToLocation?.Id
                }).ToList()
            });
    }

    public async Task<ServiceResult<WarehouseReleaseReservationResult>> ReleaseReservationsAsync(
        IEnumerable<string> reservationIds,
        CancellationToken cancellationToken = default)
    {
        var targetReservationIds = reservationIds
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (targetReservationIds.Count == 0)
        {
            return new ServiceResult<WarehouseReleaseReservationResult>(
                ServiceResultType.Success,
                new WarehouseReleaseReservationResult
                {
                    Message = "No reservation to release."
                });
        }

        var releasedReservationIds = new List<string>();
        foreach (var reservationId in targetReservationIds)
        {
            var releaseResult = await _warehouseApiClient.ReleaseReservationAsync(reservationId, cancellationToken);
            if (!releaseResult.IsSuccess)
            {
                return new ServiceResult<WarehouseReleaseReservationResult>(
                    ServiceResultType.ValidationError,
                    ErrorMessage: releaseResult.ErrorMessage ?? $"Cannot release reservation {reservationId} from Warehouse API.");
            }

            releasedReservationIds.Add(reservationId);
        }

        return new ServiceResult<WarehouseReleaseReservationResult>(
            ServiceResultType.Success,
            new WarehouseReleaseReservationResult
            {
                ReleasedReservationIds = releasedReservationIds,
                Message = $"Released {releasedReservationIds.Count} reservation(s)."
            });
    }

    public async Task<ServiceResult<WarehouseTransferResult>> TransferAsync(
        IEnumerable<WarehouseTransferItem> items,
        CancellationToken cancellationToken = default)
    {
        var requestItems = items
            .Where(x => !string.IsNullOrWhiteSpace(x.LotNo))
            .Where(x => x.Quantity > 0)
            .Where(x => x.NewLocationId > 0)
            .Select(x => new WarehouseTransferApiRequestItem
            {
                LotNo = x.LotNo.Trim(),
                Quantity = x.Quantity,
                NewLocationId = x.NewLocationId
            })
            .ToList();

        if (requestItems.Count == 0)
        {
            return new ServiceResult<WarehouseTransferResult>(
                ServiceResultType.ValidationError,
                ErrorMessage: "Transfer payload is empty.");
        }

        var transferResult = await _warehouseApiClient.TransferAsync(
            new WarehouseTransferApiRequest
            {
                Items = requestItems
            },
            cancellationToken: cancellationToken);

        if (!transferResult.IsSuccess || transferResult.Data == null)
        {
            return new ServiceResult<WarehouseTransferResult>(
                ServiceResultType.ValidationError,
                ErrorMessage: transferResult.ErrorMessage);
        }

        if (!IsSuccessfulTransferResponse(transferResult.Data))
        {
            return new ServiceResult<WarehouseTransferResult>(
                ServiceResultType.ValidationError,
                ErrorMessage: BuildTransferFailedMessage(transferResult.Data));
        }

        return new ServiceResult<WarehouseTransferResult>(
            ServiceResultType.Success,
            new WarehouseTransferResult
            {
                Message = transferResult.Data.Message,
                RawResponse = transferResult.Data.RawResponse
            });
    }

    private static bool IsSuccessfulTransferResponse(WarehouseTransferApiResponse response)
    {
        return response.Success == true &&
               string.Equals(response.Message?.Trim(), "Transfer successful", StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildTransferFailedMessage(WarehouseTransferApiResponse response)
    {
        var message = string.IsNullOrWhiteSpace(response.Message)
            ? "Warehouse transfer did not return Transfer successful."
            : $"Warehouse transfer did not return Transfer successful. Message: {response.Message.Trim()}.";

        return response.Success == false
            ? $"{message} Success: false."
            : message;
    }
}
