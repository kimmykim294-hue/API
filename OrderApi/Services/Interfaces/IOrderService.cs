using OrderApi.Dtos;
using OrderApi.Services.Common;

namespace OrderApi.Services.Interfaces;

public interface IOrderService
{
    Task<GetOrdersResponseDto> GetOrdersAsync(int page, int pageSize, string? search, string? status, DateOnly? startDate, DateOnly? endDate);
    Task<GetOrdersResponseDto> GetOrdersByMyLinesAsync(int page, int pageSize, string? search, string? status, DateOnly? startDate, DateOnly? endDate);
    Task<GetOrdersResponseDto> GetTodayOrdersAsync(int page, int pageSize, string? search, string? status);
    Task<GetOrdersResponseDto> GetOrdersNeededByDateAsync(int page, int pageSize, string? search, string? status, int dayOffset);
    Task<OrderListSummaryDto> GetOrdersSummaryAsync(bool todayOnly);
    Task<GetOrderByIdResponseDto?> GetOrderByIdAsync(int id);
    Task<CreateOrderDraftResponseDto?> GetCreateOrderDraftAsync(int id);
    Task<GetOrderLotsResponseDto?> GetOrderLotsBySubOrderIdAsync(int subOrderId, int? orderItemId = null);
    Task<GetOrderByIdResponseDto?> RefreshOrderPickupLocationsAsync(int id);
    Task<ServiceResult<SearchPrepareLotsResponseDto>> SearchPrepareLotsAsync(SearchPrepareLotsDto dto);
    Task<ServiceResult<CreateOrderResponseDto>> CreateOrderAsync(CreateOrderDto dto);
    Task<ServiceResult<CreateOrderResponseDto>> RetryWarehouseMaterialRequestAsync(int id);
    Task<ServiceResult> UpdateOrderAsync(int id, CreateOrderDto dto);
    Task<ServiceResult> ConfirmPreparingAsync(int id, ConfirmPreparingDto dto);
    Task<ServiceResult> SubmitPreparingAsync(int id, SubmitPreparingDto dto);
    Task<ServiceResult> CancelOrderAsync(int id, CancelOrderDto dto);
    Task<ServiceResult> RejectOrderAsync(int id, RejectOrderDto dto);
    Task<ServiceResult> DeleteOrderAsync(int id);
}
