namespace OrderApi.Services.Interfaces;

public interface IOrderTimelineSnapshotService
{
    Task RefreshOrderTimelineSnapshotAsync(int orderId, CancellationToken cancellationToken = default);

    Task RefreshOrderTimelineSnapshotsAsync(IEnumerable<int> orderIds, CancellationToken cancellationToken = default);
}
