using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;

namespace OrderApi.Services.Interfaces;

public interface IOrderItemService
{
    Task<PagedResultDto<CreateOrderItemResponseDto>> GetOrderItemsAsync(int page, int pageSize);
    Task<OrderItem?> GetOrderItemByIdAsync(int id);
    Task<ServiceResult<CreateOrderItemResponseDto>> CreateOrderItemAsync(CreateOrderItemByOrderIdDto dto);
    Task<ServiceResult> UpdateOrderItemAsync(int id, CreateOrderItemByOrderIdDto dto);
    Task<ServiceResult> DeleteOrderItemAsync(int id);
}
