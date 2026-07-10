namespace OrderApi.Services.Interfaces;

public interface IOrderReadModelRefreshService
{
    Task RefreshOrderSummaryAsync(int orderId, CancellationToken cancellationToken = default);

    Task RefreshOrderReadModelAsync(int orderId, CancellationToken cancellationToken = default);

    Task RefreshOrderReadModelsAsync(IEnumerable<int> orderIds, CancellationToken cancellationToken = default);
}
