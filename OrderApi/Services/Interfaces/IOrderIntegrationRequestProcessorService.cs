using OrderApi.Services.Common;

namespace OrderApi.Services.Interfaces;

public interface IOrderIntegrationRequestProcessorService
{
    Task<ServiceResult> ProcessSubmitPreparingRequestAsync(int requestId, CancellationToken cancellationToken = default);
    Task<ServiceResult> ProcessPendingSubmitPreparingRequestsAsync(int batchSize, CancellationToken cancellationToken = default);
    Task<ServiceResult> SyncTmsDispatchAsync(int orderId, CancellationToken cancellationToken = default);
}
