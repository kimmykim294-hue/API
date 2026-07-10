using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;

namespace OrderApi.Services.Interfaces;

public interface ITmsDispatchClient
{
    Task<ServiceResult<TmsDispatchSyncResponseDto>> CreatePreparingDispatchAsync(
        Order order,
        IReadOnlyDictionary<int, string>? pickupLocationsByOrderItemId = null,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<TmsDispatchSyncResponseDto>> CreatePreparingDispatchAsync(
        OrderSubOrder subOrder,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<TmsDispatchSyncResponseDto>> UpdatePreparingDispatchAsync(
        Order order,
        IReadOnlyDictionary<int, string>? pickupLocationsByOrderItemId = null,
        CancellationToken cancellationToken = default);
    Task<ServiceResult<TmsDispatchSyncResponseDto>> UpdatePreparingDispatchAsync(
        OrderSubOrder subOrder,
        CancellationToken cancellationToken = default);
}
