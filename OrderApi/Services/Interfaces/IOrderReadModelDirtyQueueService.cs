namespace OrderApi.Services.Interfaces;

public interface IOrderReadModelDirtyQueueService
{
    Task EnqueueOrderAsync(int orderId, CancellationToken cancellationToken = default);

    Task EnqueueOrdersAsync(IEnumerable<int> orderIds, CancellationToken cancellationToken = default);
}
