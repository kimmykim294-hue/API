using OrderApi.Dtos;

namespace OrderApi.Services.Interfaces;

public interface IScopeRequestNotificationService
{
    Task CreateAsync(
        string recipientAuthUserKey,
        string type,
        string title,
        string message,
        int? scopeRequestId,
        string? actionUrl,
        string dedupeKey,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ScopeRequestNotificationResponseDto>> GetMyNotificationsAsync(
        bool? unreadOnly,
        CancellationToken cancellationToken = default);

    Task<int> GetMyNotificationCountAsync(
        bool? unreadOnly = null,
        CancellationToken cancellationToken = default);

    Task MarkAsReadAsync(int id, CancellationToken cancellationToken = default);

    Task MarkScopeRequestAsReadAsync(
        int scopeRequestId,
        CancellationToken cancellationToken = default);
}
