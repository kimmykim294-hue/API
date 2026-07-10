using OrderApi.Services.Common;

namespace OrderApi.Services.External.Warehouse;

public interface IWarehouseApiClient
{
    Task<ServiceResult<WarehouseMasterWorkOrdersApiResponse>> GetMasterWorkOrdersPageAsync(
        string workOrderNo,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseMasterWorkOrdersApiResponse>> SearchMasterWorkOrdersPageAsync(
        string? moNumber,
        string? model,
        string? line,
        string? status,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseMasterLocationsApiResponse>> GetMasterLocationsPageAsync(
        int type,
        int page,
        int pageSize,
        string? search = null,
        bool? isActive = true,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseLotsPageApiResponse>> GetWorkOrderLotsPageAsync(
        string workOrderNo,
        int page,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseStockSummaryApiResponse>> GetStockSummaryByWorkOrderAsync(
        WarehouseGetStockSummaryApiRequest requestBody,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseMaterialRequestsApiResponse>> CreateMaterialRequestAsync(
        WarehouseMaterialRequestsApiRequest requestBody,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseLotChangeStatusApiResponse>> ChangeLotStatusAsync(
        WarehouseLotChangeStatusApiRequest requestBody,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseMaterialRequestAssignApiResponse>> AssignMaterialRequestAsync(
        WarehouseMaterialRequestAssignApiRequest requestBody,
        IReadOnlyCollection<WarehouseMaterialRequestAssignImageApiItem>? images = null,
        string? authorizationHeader = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseLotsPageApiResponse>> SearchInventoryLotsAsync(
        WarehouseInventoryLotsApiRequest requestBody,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseLotDetailApiResponse>> GetLotByLotNoAsync(
        string lotNo,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<List<WarehouseReservationApiItem>>> GetReservationsByLinkOrderNoAsync(
        string linkOrderNo,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseReserveApiResponse>> ReserveAsync(
        WarehouseReserveApiRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseReleaseReservationApiResponse>> ReleaseReservationAsync(
        string reservationId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult<WarehouseTransferApiResponse>> TransferAsync(
        WarehouseTransferApiRequest request,
        string? idempotencyKey = null,
        CancellationToken cancellationToken = default);
}
