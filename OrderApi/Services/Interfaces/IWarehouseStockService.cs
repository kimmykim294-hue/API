using OrderApi.Services.Common;

namespace OrderApi.Services.Interfaces;

public interface IWarehouseStockService
{
    Task<ServiceResult<string>> GetLineByWorkOrderNoAsync(
        string workOrderNo,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<Dictionary<string, WarehouseStockQuantity>>> GetOnHandByWorkOrderAndPartNosAsync(
        string workOrderNo,
        IEnumerable<string> partNos,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<Dictionary<string, WarehouseStockQuantity>>> GetOnHandByWorkOrderAndPartNosAsync(
        string workOrderNo,
        IEnumerable<string> partNos,
        string? locationType,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<Dictionary<string, WarehouseStockQuantity>>> GetOnHandByWorkOrderAndPartNosForAllLocationTypesAsync(
        string workOrderNo,
        IEnumerable<string> partNos,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<Dictionary<string, string>>> GetLotLocationSnapshotsByLotNosAsync(
        IEnumerable<string> lotNos,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<Dictionary<string, string>>> GetReservationLocationSnapshotsByOrderNoAsync(
        string orderNo,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseReserveResult>> ReserveAsync(
        IEnumerable<WarehouseReserveItem> items,
        string orderNo,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseReleaseReservationResult>> ReleaseReservationsAsync(
        IEnumerable<string> reservationIds,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseTransferResult>> TransferAsync(
        IEnumerable<WarehouseTransferItem> items,
        CancellationToken cancellationToken = default);
}

public sealed class WarehouseStockQuantity
{
    public decimal OnHandQty { get; set; }
    public decimal ReservedQty { get; set; }
    public decimal ConsumedQty { get; set; }
    public decimal AvailableQty { get; set; }
    public int LotCount { get; set; }
    public List<WarehouseStockLotDetail> LotDetails { get; set; } = new();
}

public sealed class WarehouseStockLotDetail
{
    public string LotNo { get; set; } = string.Empty;
    public string LocationType { get; set; } = string.Empty;
    public string LocationCode { get; set; } = string.Empty;
    public decimal OnHandQty { get; set; }
    public decimal ReservedQty { get; set; }
    public decimal ConsumedQty { get; set; }
    public decimal AvailableQty { get; set; }
}

public sealed class WarehouseReserveItem
{
    public string PartNo { get; set; } = string.Empty;
    public string WorkOrderNo { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public int LocationId { get; set; }
    public string LineCode { get; set; } = string.Empty;

}

public sealed class WarehouseReserveResult
{
    public string? ReservationId { get; set; }
    public string Message { get; set; } = string.Empty;
    public List<WarehouseReservedItem> ReservedItems { get; set; } = new();
}

public sealed class WarehouseReservedItem
{
    public string? ReservationId { get; set; }
    public string PartNo { get; set; } = string.Empty;
    public string LotNo { get; set; } = string.Empty;
    public decimal Reserved { get; set; }
    public int? FromLocationId { get; set; }
    public int? ToLocationId { get; set; }
}

public sealed class WarehouseReleaseReservationResult
{
    public List<string> ReleasedReservationIds { get; set; } = new();
    public string Message { get; set; } = string.Empty;
}

public sealed class WarehouseTransferItem
{
    public string LotNo { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public int NewLocationId { get; set; }
}

public sealed class WarehouseTransferResult
{
    public string Message { get; set; } = string.Empty;
    public string? RawResponse { get; set; }
}
