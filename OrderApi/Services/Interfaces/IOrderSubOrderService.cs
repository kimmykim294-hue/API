using OrderApi.Dtos;
using OrderApi.Services.Common;
using Microsoft.AspNetCore.Http;

namespace OrderApi.Services.Interfaces;

public interface IOrderSubOrderService
{
    Task<GetSubOrdersResponseDto> GetSubOrdersAsync(
        int page,
        int pageSize,
        string? search,
        string? status,
        string? locationType,
        DateOnly? startDate,
        DateOnly? endDate,
        bool filterByTimeToUseDate = false);

    Task<OrderListSummaryDto> GetSubOrdersSummaryAsync(bool todayOnly);

    Task<List<SubOrderDetailDto>> GetSubOrdersByOrderIdAsync(int orderId, int? subOrderId = null, int? orderItemId = null);

    Task<SubOrderDetailDto?> GetSubOrderLotsByIdAsync(int subOrderId, int? orderItemId = null);

    Task<SubOrderDetailDto?> GetSubOrderByIdAsync(int id);

    Task<ServiceResult> ConfirmPreparingAsync(int id, ConfirmPreparingDto dto);

    Task<ServiceResult> SubmitPreparingAsync(int id, SubmitSubOrderPreparingDto dto, IReadOnlyCollection<IFormFile> images);

    Task<ServiceResult> RetryTmsDispatchAsync(int id);

    Task<ServiceResult> CancelOrderAsync(int id, CancelOrderDto dto);

    Task<ServiceResult> RejectOrderAsync(int id, RejectOrderDto dto);
}
