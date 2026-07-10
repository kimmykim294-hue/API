using System.Security.Claims;

namespace OrderApi.Realtime;

public interface IRealtimeAudienceResolver
{
    Task<IReadOnlyCollection<string>> ResolveConnectionGroupsAsync(
        ClaimsPrincipal user,
        CancellationToken cancellationToken = default);

    IReadOnlyCollection<string> ResolveOrderAudienceGroups(
        int orderId,
        string? createdByAuthUserKey,
        string? dropoffStation,
        string? locationType);

    IReadOnlyCollection<string> ResolveNotificationAudienceGroups(
        IEnumerable<string> recipientAuthUserKeys);
}
