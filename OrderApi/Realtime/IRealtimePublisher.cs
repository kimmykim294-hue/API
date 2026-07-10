namespace OrderApi.Realtime;

public interface IRealtimePublisher
{
    Task PublishOrderStatusChangedAsync(OrderStatusChangedRealtimeDto dto, CancellationToken cancellationToken = default);

    Task PublishOrderCreatedAsync(OrderCreatedRealtimeDto dto, CancellationToken cancellationToken = default);

    Task PublishNotificationCreatedAsync(NotificationCreatedRealtimeDto dto, CancellationToken cancellationToken = default);

    Task PublishNotificationReadAsync(NotificationReadRealtimeDto dto, CancellationToken cancellationToken = default);
}
