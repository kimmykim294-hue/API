using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Dtos;
using OrderApi.Models;
using OrderApi.Realtime;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class ScopeRequestNotificationService : IScopeRequestNotificationService
{
    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IRealtimePublisher _realtimePublisher;
    private readonly ILogger<ScopeRequestNotificationService> _logger;

    public ScopeRequestNotificationService(
        AppDbContext context,
        IHttpContextAccessor httpContextAccessor,
        IRealtimePublisher realtimePublisher,
        ILogger<ScopeRequestNotificationService> logger)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _realtimePublisher = realtimePublisher;
        _logger = logger;
    }

    public async Task CreateAsync(
        string recipientAuthUserKey,
        string type,
        string title,
        string message,
        int? scopeRequestId,
        string? actionUrl,
        string dedupeKey,
        CancellationToken cancellationToken = default)
    {
        var normalizedRecipient = recipientAuthUserKey.Trim();
        if (string.IsNullOrWhiteSpace(normalizedRecipient))
        {
            return;
        }

        var exists = await _context.Set<ScopeRequestNotification>()
            .AsNoTracking()
            .AnyAsync(x => x.RecipientAuthUserKey == normalizedRecipient && x.DedupeKey == dedupeKey, cancellationToken);
        if (exists)
        {
            return;
        }

        var recipientProfile = await _context.AppUsers
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.AuthUserKey == normalizedRecipient && x.IsActive, cancellationToken);
        if (recipientProfile == null)
        {
            return;
        }

        var notification = new ScopeRequestNotification
        {
            Type = type,
            RecipientAuthUserKey = recipientProfile.AuthUserKey,
            RecipientUserId = recipientProfile.Id,
            RecipientDisplayName = recipientProfile.DisplayName,
            ScopeRequestId = scopeRequestId,
            Title = title,
            Message = message,
            ActionUrl = actionUrl,
            DedupeKey = dedupeKey,
            IsRead = false,
            CreatedAt = DateTime.UtcNow
        };

        _context.Set<ScopeRequestNotification>().Add(notification);
        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            await _realtimePublisher.PublishNotificationCreatedAsync(
                new NotificationCreatedRealtimeDto
                {
                    RecipientAuthUserKey = recipientProfile.AuthUserKey,
                    ShipmentId = string.Empty,
                    LotNos = Array.Empty<string>(),
                    CreatedCount = 1,
                    CreatedAt = notification.CreatedAt
                },
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish scope request notification for {Recipient}.", recipientProfile.AuthUserKey);
        }
    }

    public async Task<IReadOnlyList<ScopeRequestNotificationResponseDto>> GetMyNotificationsAsync(
        bool? unreadOnly,
        CancellationToken cancellationToken = default)
    {
        var authUserKey = ResolveAuthUserKey();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return Array.Empty<ScopeRequestNotificationResponseDto>();
        }

        var query = _context.Set<ScopeRequestNotification>()
            .AsNoTracking()
            .Where(x => x.RecipientAuthUserKey == authUserKey);

        if (unreadOnly != false)
        {
            query = query.Where(x => !x.IsRead);
        }
        else
        {
            query = query.Where(x => x.IsRead);
        }

        var notifications = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.Id)
            .Select(x => new ScopeRequestNotificationResponseDto
            {
                Id = x.Id,
                Type = x.Type,
                ScopeRequestId = x.ScopeRequestId,
                Title = x.Title,
                Message = x.Message,
                ActionUrl = x.ActionUrl,
                IsRead = x.IsRead,
                CreatedAt = x.CreatedAt,
                ReadAt = x.ReadAt
            })
            .ToListAsync(cancellationToken);

        if (notifications.Count == 0)
        {
            return notifications;
        }

        var approvedUnreadIds = await _context.Set<ScopeRequestNotification>()
            .Where(x =>
                x.RecipientAuthUserKey == authUserKey &&
                !x.IsRead &&
                (x.Type == "SCOPE_REQUEST_APPROVED" ||
                 x.Type == "SCOPE_REQUEST_REJECTED"))
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);

        if (approvedUnreadIds.Count == 0)
        {
            return notifications;
        }

        var readAt = DateTime.UtcNow;
        var approvedUnreadNotifications = await _context.Set<ScopeRequestNotification>()
            .Where(x => approvedUnreadIds.Contains(x.Id))
            .ToListAsync(cancellationToken);

        foreach (var notification in approvedUnreadNotifications)
        {
            notification.IsRead = true;
            notification.ReadAt = readAt;
        }

        await _context.SaveChangesAsync(cancellationToken);

        var approvedUnreadIdSet = approvedUnreadIds.ToHashSet();
        foreach (var notification in notifications.Where(x => approvedUnreadIdSet.Contains(x.Id)))
        {
            notification.IsRead = true;
            notification.ReadAt = readAt;
        }

        return notifications;
    }

    public async Task<int> GetMyNotificationCountAsync(
        bool? unreadOnly = null,
        CancellationToken cancellationToken = default)
    {
        var authUserKey = ResolveAuthUserKey();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return 0;
        }

        var query = _context.Set<ScopeRequestNotification>()
            .AsNoTracking()
            .Where(x => x.RecipientAuthUserKey == authUserKey);

        if (unreadOnly != false)
        {
            query = query.Where(x => !x.IsRead);
        }
        else
        {
            query = query.Where(x => x.IsRead);
        }

        return await query.CountAsync(cancellationToken);
    }

    public async Task MarkAsReadAsync(int id, CancellationToken cancellationToken = default)
    {
        var authUserKey = ResolveAuthUserKey();
        if (string.IsNullOrWhiteSpace(authUserKey))
        {
            return;
        }

        var notification = await _context.Set<ScopeRequestNotification>()
            .FirstOrDefaultAsync(x => x.Id == id && x.RecipientAuthUserKey == authUserKey, cancellationToken);
        if (notification == null || notification.IsRead)
        {
            return;
        }

        notification.IsRead = true;
        notification.ReadAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkScopeRequestAsReadAsync(
        int scopeRequestId,
        CancellationToken cancellationToken = default)
    {
        var notifications = await _context.Set<ScopeRequestNotification>()
            .Where(x =>
                x.ScopeRequestId == scopeRequestId &&
                x.Type == "SCOPE_REQUEST_CREATED" &&
                !x.IsRead)
            .ToListAsync(cancellationToken);

        if (notifications.Count == 0)
        {
            return;
        }

        foreach (var notification in notifications)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private string? ResolveAuthUserKey()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        foreach (var claimType in new[]
        {
            ClaimTypes.NameIdentifier,
            "sub",
            "preferred_username",
            "unique_name",
            ClaimTypes.Name,
            "name"
        })
        {
            var value = user.FindFirst(claimType)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return null;
    }
}
