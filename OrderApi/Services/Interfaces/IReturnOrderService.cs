using OrderApi.Dtos;
using OrderApi.Services.Common;

namespace OrderApi.Services.Interfaces;

public interface IReturnOrderService
{
    Task<ServiceResult<ReturnOrderResponseDto>> CreateReturnOrderAsync(CreateReturnOrderDto dto, IReadOnlyCollection<IFormFile> images);
    Task<ServiceResult<ReturnOrderResponseDto>> RetryReturnExternalSyncAsync(int id);
    Task<PagedResultDto<ReturnOrderTodayListItemDto>> GetReturnOrdersAsync(int page, int pageSize, string? search, string? status, DateOnly? startDate, DateOnly? endDate);
    Task<PagedResultDto<ReturnOrderTodayListItemDto>> GetTodayReturnOrdersAsync(int page, int pageSize, string? search, string? status, DateOnly? startDate, DateOnly? endDate);
    Task<ReturnOrderSummaryDto> GetReturnOrdersSummaryAsync(bool todayOnly);
    Task<ServiceResult<ReturnOrderResponseDto>> GetReturnOrderByIdAsync(int id);
}
