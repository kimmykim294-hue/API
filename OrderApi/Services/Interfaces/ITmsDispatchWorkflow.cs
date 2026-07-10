using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Services.Common;

namespace OrderApi.Services.Interfaces;

public interface ITmsDispatchWorkflow
{
    Task<ServiceResult<TmsDispatchSyncResponseDto>> DispatchAsync(
        OrderSubOrder subOrder,
        CancellationToken cancellationToken = default);
}
