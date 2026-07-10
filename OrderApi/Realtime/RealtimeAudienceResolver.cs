using System.Security.Claims;
using Microsoft.Extensions.Caching.Memory;
using OrderApi.Authorization;
using OrderApi.Services.Interfaces;

namespace OrderApi.Realtime;

public class RealtimeAudienceResolver : IRealtimeAudienceResolver
{
    private static readonly TimeSpan ConnectionGroupCacheDuration = TimeSpan.FromMinutes(1);
    private readonly IAccessPolicyService _accessPolicyService;
    private readonly ICurrentUserPermissionService _permissionService;
    private readonly IMemoryCache _memoryCache;

    public RealtimeAudienceResolver(
        IAccessPolicyService accessPolicyService,
        ICurrentUserPermissionService permissionService,
        IMemoryCache memoryCache)
    {
        _accessPolicyService = accessPolicyService;
        _permissionService = permissionService;
        _memoryCache = memoryCache;
    }

    public async Task<IReadOnlyCollection<string>> ResolveConnectionGroupsAsync(
        ClaimsPrincipal user,
        CancellationToken cancellationToken = default)
    {
        var authUserKey = await _accessPolicyService.GetCurrentUserAuthUserKeyAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return await ResolveConnectionGroupsCoreAsync(authUserKey ?? string.Empty, user, cancellationToken);
        }

        var cacheKey = BuildConnectionGroupsCacheKey(authUserKey, user);
        if (_memoryCache.TryGetValue(cacheKey, out IReadOnlyCollection<string>? cachedGroups) &&
            cachedGroups != null)
        {
            return cachedGroups;
        }

        var resolvedGroups = await ResolveConnectionGroupsCoreAsync(authUserKey, user, cancellationToken);
        _memoryCache.Set(
            cacheKey,
            resolvedGroups,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = ConnectionGroupCacheDuration,
                SlidingExpiration = ConnectionGroupCacheDuration
            });

        return resolvedGroups;
    }

    private async Task<IReadOnlyCollection<string>> ResolveConnectionGroupsCoreAsync(
        string authUserKey,
        ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        var groups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(authUserKey))
        {
            groups.Add(RealtimeGroupNames.User(authUserKey));
        }

        foreach (var role in user.FindAll(ClaimTypes.Role)
                     .Select(x => x.Value)
                     .Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            groups.Add(RealtimeGroupNames.Role(role));
        }

        foreach (var role in user.FindAll("role")
                     .Select(x => x.Value)
                     .Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            groups.Add(RealtimeGroupNames.Role(role));
        }

        if (await _accessPolicyService.CanViewAllOrdersAsync(cancellationToken))
        {
            groups.Add(RealtimeGroupNames.Permission(PermissionCatalog.OrdersViewAll));
        }

        if (await _accessPolicyService.CanViewOrdersByResponsibleLinesAsync(cancellationToken))
        {
            groups.Add(RealtimeGroupNames.Permission(PermissionCatalog.OrdersViewByResponsibleLines));

            var accessibleDropoffStations = await _accessPolicyService.GetAccessibleDropoffStationsAsync(cancellationToken);
            foreach (var dropoffStation in accessibleDropoffStations)
            {
                if (!string.IsNullOrWhiteSpace(dropoffStation))
                {
                    groups.Add(RealtimeGroupNames.DropoffStation(dropoffStation));
                }
            }
        }
        else if (await _accessPolicyService.ShouldRestrictOrdersToCreatedByCurrentUserAsync(cancellationToken))
        {
            groups.Add(RealtimeGroupNames.Permission(PermissionCatalog.OrdersViewCreatedByCurrentUser));
        }

        var accessibleLocationTypes = await _accessPolicyService.GetAccessibleSubOrderLocationTypesAsync(cancellationToken);
        foreach (var locationType in accessibleLocationTypes)
        {
            if (!string.IsNullOrWhiteSpace(locationType))
            {
                groups.Add(RealtimeGroupNames.LocationType(locationType));
            }
        }

        if (_permissionService.HasPermission(PermissionCatalog.NotificationsViewLotArrivedOwn))
        {
            groups.Add(RealtimeGroupNames.Permission(PermissionCatalog.NotificationsViewLotArrivedOwn));
        }

        if (_permissionService.HasPermission(PermissionCatalog.NotificationsViewLotArrivedByResponsibleLines))
        {
            groups.Add(RealtimeGroupNames.Permission(PermissionCatalog.NotificationsViewLotArrivedByResponsibleLines));
        }

        if (_permissionService.HasPermission(PermissionCatalog.NotificationsViewLotArrivedByLocationTypesWithoutResponsibleLines))
        {
            groups.Add(RealtimeGroupNames.Permission(PermissionCatalog.NotificationsViewLotArrivedByLocationTypesWithoutResponsibleLines));
        }

        return groups.ToArray();
    }

    private static string BuildConnectionGroupsCacheKey(string authUserKey, ClaimsPrincipal user)
    {
        var normalizedAuthUserKey = authUserKey.Trim().ToLowerInvariant();
        var roleSignature = string.Join(
            '|',
            user.FindAll(ClaimTypes.Role)
                .Select(x => x.Value)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim().ToLowerInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase));

        var altRoleSignature = string.Join(
            '|',
            user.FindAll("role")
                .Select(x => x.Value)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim().ToLowerInvariant())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase));

        return $"realtime-connection-groups:{normalizedAuthUserKey}:{roleSignature}:{altRoleSignature}";
    }

    public IReadOnlyCollection<string> ResolveOrderAudienceGroups(
        int orderId,
        string? createdByAuthUserKey,
        string? dropoffStation,
        string? locationType)
    {
        var groups = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            RealtimeGroupNames.Order(orderId),
            RealtimeGroupNames.Permission(PermissionCatalog.OrdersViewAll)
        };

        if (!string.IsNullOrWhiteSpace(createdByAuthUserKey))
        {
            groups.Add(RealtimeGroupNames.User(createdByAuthUserKey));
        }

        if (!string.IsNullOrWhiteSpace(dropoffStation))
        {
            groups.Add(RealtimeGroupNames.DropoffStation(dropoffStation));
        }

        if (!string.IsNullOrWhiteSpace(locationType))
        {
            groups.Add(RealtimeGroupNames.LocationType(locationType));
        }

        return groups.ToArray();
    }

    public IReadOnlyCollection<string> ResolveNotificationAudienceGroups(
        IEnumerable<string> recipientAuthUserKeys)
    {
        return recipientAuthUserKeys
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(RealtimeGroupNames.User)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}
