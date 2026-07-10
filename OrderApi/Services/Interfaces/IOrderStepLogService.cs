using OrderApi.Dtos;
namespace OrderApi.Services.Interfaces;

public interface IOrderStepLogService
{
    Task<PagedResultDto<OrderStepLogResponseDto>> GetOrderStepLogsByOrderIdAsync(int orderId, int page, int pageSize, string? search);
}
