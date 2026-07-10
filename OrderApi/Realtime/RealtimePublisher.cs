using Microsoft.AspNetCore.SignalR;

namespace OrderApi.Realtime;

public class RealtimePublisher : IRealtimePublisher
{
    private readonly IHubContext<OrderHub> _hubContext;
    private readonly IRealtimeAudienceResolver _audienceResolver;
    private readonly ILogger<RealtimePublisher> _logger;

    public RealtimePublisher(
        IHubContext<OrderHub> hubContext,
        IRealtimeAudienceResolver audienceResolver,
        ILogger<RealtimePublisher> logger)
    {
        _hubContext = hubContext;
        _audienceResolver = audienceResolver;
        _logger = logger;
    }

    public Task PublishOrderStatusChangedAsync(
        OrderStatusChangedRealtimeDto dto,
        CancellationToken cancellationToken = default)
    {
        var targetGroups = _audienceResolver.ResolveOrderAudienceGroups(
            dto.OrderId,
            dto.CreatedByAuthUserKey,
            dto.DropoffStation,
            dto.LocationType);

        return SendToGroupsAsync(
            RealtimeEventNames.OrderStatusChanged,
            dto,
            targetGroups,
            cancellationToken);
    }

    public Task PublishOrderCreatedAsync(
        OrderCreatedRealtimeDto dto,
        CancellationToken cancellationToken = default)
    {
        var targetGroups = _audienceResolver.ResolveOrderAudienceGroups(
            dto.OrderId,
            dto.CreatedByAuthUserKey,
            dto.DropoffStation,
            locationType: null);

        return SendToGroupsAsync(
            RealtimeEventNames.OrderCreated,
            dto,
            targetGroups,
            cancellationToken);
    }

    public Task PublishNotificationCreatedAsync(
        NotificationCreatedRealtimeDto dto,
        CancellationToken cancellationToken = default)
    {
        var targetGroups = _audienceResolver.ResolveNotificationAudienceGroups(
            new[] { dto.RecipientAuthUserKey });

        return SendToGroupsAsync(
            RealtimeEventNames.NotificationCreated,
            dto,
            targetGroups,
            cancellationToken);
    }

    public Task PublishNotificationReadAsync(
        NotificationReadRealtimeDto dto,
        CancellationToken cancellationToken = default)
    {
        var targetGroups = _audienceResolver.ResolveNotificationAudienceGroups(
            new[] { dto.RecipientAuthUserKey });

        return SendToGroupsAsync(
            RealtimeEventNames.NotificationRead,
            dto,
            targetGroups,
            cancellationToken);
    }

    private async Task SendToGroupsAsync<T>(
        string eventName,
        T payload,
        IReadOnlyCollection<string> targetGroups,
        CancellationToken cancellationToken)
    {
        var groups = targetGroups
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (groups.Length == 0)
        {
            _logger.LogDebug("Skipping realtime event {EventName} because no target groups were resolved.", eventName);
            return;
        }

        try
        {
            await _hubContext.Clients.Groups(groups)
                .SendAsync(eventName, payload, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish realtime event {EventName}.", eventName);
        }
    }
}
