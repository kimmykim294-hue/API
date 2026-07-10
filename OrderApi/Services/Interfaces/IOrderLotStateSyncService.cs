namespace OrderApi.Services.Interfaces;

public interface IOrderLotStateSyncService
{
    Task<IReadOnlyCollection<int>> SyncOrdersAsync(
        IEnumerable<int> orderIds,
        DateTime? stepAt = null,
        string? actionByName = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<int>> SyncOrdersWithReceivedLotsAsync(CancellationToken cancellationToken = default);
}
