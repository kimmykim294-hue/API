using Microsoft.EntityFrameworkCore;
using OrderApi.Authorization;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Models;
using OrderApi.Realtime;
using OrderApi.Services.Common;

namespace OrderApi.Services.Implementations;

public sealed class OrderDeadlineAlertHostedService : BackgroundService
{
    private const int DefaultPollSeconds = 60;
    private const int DefaultBatchSize = 250;
    private const int ConfirmWarningMinutes = 30;
    private const int ConfirmCriticalMinutes = 20;
    private const int ShipmentWarningMinutes = 15;
    private const int OverdueRepeatMinutes = 10;

    private static readonly string[] ActiveOrderStatuses =
    [
        OrderStatusMapper.ToDb(OrderStatus.PENDING),
        OrderStatusMapper.ToDb(OrderStatus.PREPARING)
    ];

    private static readonly string[] TerminalOrderStatuses =
    [
        OrderStatusMapper.ToDb(OrderStatus.COMPLETE),
        OrderStatusMapper.ToDb(OrderStatus.CANCEL),
        OrderStatusMapper.ToDb(OrderStatus.REJECT)
    ];

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OrderDeadlineAlertHostedService> _logger;

    public OrderDeadlineAlertHostedService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<OrderDeadlineAlertHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var settings = GetSettings();

            try
            {
                if (settings.Enabled)
                {
                    await ProcessAsync(settings, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Order deadline alert processing failed.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(settings.PollSeconds), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task ProcessAsync(DeadlineAlertSettings settings, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var realtimePublisher = scope.ServiceProvider.GetRequiredService<IRealtimePublisher>();

        var now = DateTime.UtcNow;
        var lookAhead = Math.Max(ConfirmWarningMinutes, ShipmentWarningMinutes);

        var orders = await context.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(x => x.SubOrders)
            .Where(x => ActiveOrderStatuses.Contains(x.CurrentStatus))
            .Where(x => !TerminalOrderStatuses.Contains(x.CurrentStatus))
            .Where(x => x.TimeToUse.HasValue)
            .Where(x => x.TimeToUse <= now.AddMinutes(lookAhead))
            .OrderBy(x => x.TimeToUse)
            .ThenBy(x => x.Id)
            .Take(settings.BatchSize)
            .ToListAsync(cancellationToken);

        if (orders.Count == 0)
        {
            return;
        }

        var activeUsers = await context.AppUsers
            .AsNoTracking()
            .Include(x => x.Department)
            .Where(x => x.IsActive)
            .ToListAsync(cancellationToken);

        var recipientsByAuthUserKey = activeUsers
            .Where(x => !string.IsNullOrWhiteSpace(x.AuthUserKey))
            .GroupBy(x => x.AuthUserKey.Trim(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var drafts = new List<DeadlineNotificationDraft>();

        foreach (var order in orders)
        {
            if (!order.TimeToUse.HasValue)
            {
                continue;
            }

            var stage = ResolveStage(order.CurrentStatus, order.TimeToUse.Value, now);
            if (stage == null)
            {
                continue;
            }

            var recipientAuthUserKeys = ResolveRecipientAuthUserKeys(
                order,
                activeUsers,
                recipientsByAuthUserKey);

            if (recipientAuthUserKeys.Count == 0)
            {
                continue;
            }

            foreach (var recipientAuthUserKey in recipientAuthUserKeys)
            {
                var dedupeKey = BuildDedupeKey(order.Id, recipientAuthUserKey, stage.Key);
                drafts.Add(new DeadlineNotificationDraft(
                    recipientAuthUserKey,
                    order.Id,
                    order.OrderNo,
                    order.Line,
                    order.CreatedByAuthUserKey,
                    order.CreatedByName,
                    order.TimeToUse.Value,
                    stage.Type,
                    stage.Title,
                    stage.Message,
                    dedupeKey));
            }
        }

        if (drafts.Count == 0)
        {
            return;
        }

        var existingKeys = await GetExistingDedupeKeysAsync(context, drafts, cancellationToken);
        var rowsToInsert = drafts
            .Where(x => !existingKeys.Contains(BuildRecipientDedupeKey(x.RecipientAuthUserKey, x.DedupeKey)))
            .GroupBy(x => BuildRecipientDedupeKey(x.RecipientAuthUserKey, x.DedupeKey), StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .Select(x => new OrderNotification
            {
                Type = x.Type,
                RecipientAuthUserKey = x.RecipientAuthUserKey,
                RecipientDisplayName = recipientsByAuthUserKey.TryGetValue(x.RecipientAuthUserKey, out var recipient)
                    ? recipient.DisplayName
                    : string.Empty,
                OrderId = x.OrderId,
                OrderNo = x.OrderNo,
                Line = x.Line,
                DeliveryBy = x.OrderNo,
                TransportMode = string.Empty,
                ShipmentId = string.Empty,
                LotNo = null,
                MaterialNo = string.Empty,
                MaterialDes = string.Empty,
                Title = x.Title,
                Message = x.Message,
                ActionUrl = $"/orders/{x.OrderId}",
                DedupeKey = x.DedupeKey,
                IsRead = false,
                CreatedAt = now
            })
            .ToList();

        if (rowsToInsert.Count == 0)
        {
            return;
        }

        context.OrderNotifications.AddRange(rowsToInsert);
        await context.SaveChangesAsync(cancellationToken);

        foreach (var recipientGroup in rowsToInsert.GroupBy(x => x.RecipientAuthUserKey, StringComparer.OrdinalIgnoreCase))
        {
            await realtimePublisher.PublishNotificationCreatedAsync(
                new NotificationCreatedRealtimeDto
                {
                    RecipientAuthUserKey = recipientGroup.Key,
                    ShipmentId = string.Empty,
                    LotNos = Array.Empty<string>(),
                    CreatedCount = recipientGroup.Count(),
                    CreatedAt = now
                },
                cancellationToken);
        }

        _logger.LogInformation(
            "Created {NotificationCount} order deadline notifications for {OrderCount} orders.",
            rowsToInsert.Count,
            orders.Count);
    }

    private async Task<HashSet<string>> GetExistingDedupeKeysAsync(
        AppDbContext context,
        IReadOnlyCollection<DeadlineNotificationDraft> drafts,
        CancellationToken cancellationToken)
    {
        var recipientKeys = drafts
            .Select(x => x.RecipientAuthUserKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var dedupeKeys = drafts
            .Select(x => x.DedupeKey)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (recipientKeys.Count == 0 || dedupeKeys.Count == 0)
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }

        var existingRows = await context.OrderNotifications
            .AsNoTracking()
            .Where(x => recipientKeys.Contains(x.RecipientAuthUserKey) && dedupeKeys.Contains(x.DedupeKey))
            .Select(x => new { x.RecipientAuthUserKey, x.DedupeKey })
            .ToListAsync(cancellationToken);

        return existingRows
            .Select(x => BuildRecipientDedupeKey(x.RecipientAuthUserKey, x.DedupeKey))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static IReadOnlyCollection<string> ResolveRecipientAuthUserKeys(
        Order order,
        IReadOnlyCollection<AppUser> activeUsers,
        IReadOnlyDictionary<string, AppUser> recipientsByAuthUserKey)
    {
        var recipients = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(order.CreatedByAuthUserKey) &&
            recipientsByAuthUserKey.ContainsKey(order.CreatedByAuthUserKey.Trim()))
        {
            recipients.Add(order.CreatedByAuthUserKey.Trim());
        }

        var departments = order.SubOrders
            .Select(x => NormalizeDepartmentFromLocationType(x.LocationType))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var department in departments)
        {
            foreach (var supervisor in activeUsers.Where(x => OrderDeadlineAlertRules.IsSupervisorForDepartment(x, department!)))
            {
                if (!string.IsNullOrWhiteSpace(supervisor.AuthUserKey))
                {
                    recipients.Add(supervisor.AuthUserKey.Trim());
                }
            }
        }

        return recipients.ToArray();
    }

    private static DeadlineAlertStage? ResolveStage(
        string? currentStatus,
        DateTime timeToUse,
        DateTime now)
    {
        var status = NormalizeStatus(currentStatus);
        if (status == null)
        {
            return null;
        }

        var remaining = timeToUse - now;
        var minutesLeft = remaining.TotalMinutes;

        if (status == OrderStatusMapper.ToDb(OrderStatus.PENDING))
        {
            if (remaining > TimeSpan.FromMinutes(ConfirmWarningMinutes))
            {
                return null;
            }

            if (remaining > TimeSpan.FromMinutes(ConfirmCriticalMinutes))
            {
                return new DeadlineAlertStage(
                    "TIME_TO_USE_CONFIRM_REMINDER",
                    "Confirm Order Reminder",
                    $"Order is due at {timeToUse:O}. Please confirm it now.",
                    "CONFIRM_30");
            }

            if (remaining > TimeSpan.Zero)
            {
                return new DeadlineAlertStage(
                    "TIME_TO_USE_CONFIRM_CRITICAL",
                    "Confirm Order Urgent",
                    $"Order is due at {timeToUse:O}. Confirm now or it will be overdue.",
                    "CONFIRM_20");
            }

            return new DeadlineAlertStage(
                "TIME_TO_USE_OVERDUE",
                "Order Overdue",
                $"Order is overdue for confirmation. TimeToUse was {timeToUse:O}.",
                BuildOverdueBucket("CONFIRM", minutesLeft));
        }

        if (status == OrderStatusMapper.ToDb(OrderStatus.PREPARING))
        {
            if (remaining > TimeSpan.FromMinutes(ShipmentWarningMinutes))
            {
                return null;
            }

            if (remaining > TimeSpan.Zero)
            {
                return new DeadlineAlertStage(
                    "TIME_TO_USE_SHIPMENT_REMINDER",
                    "Shipment Reminder",
                    $"Order is due at {timeToUse:O}. Please ship it now.",
                    "SHIPMENT_15");
            }

            return new DeadlineAlertStage(
                "TIME_TO_USE_OVERDUE",
                "Shipment Overdue",
                $"Order is overdue for shipment. TimeToUse was {timeToUse:O}.",
                BuildOverdueBucket("SHIPMENT", minutesLeft));
        }

        return null;
    }

    private static string BuildOverdueBucket(string prefix, double minutesLeft)
    {
        var overdueMinutes = Math.Abs(minutesLeft);
        var bucket = Math.Max(1, (int)Math.Floor(overdueMinutes / OverdueRepeatMinutes) + 1);
        return $"{prefix}_OVERDUE_{bucket}";
    }

    private static string? NormalizeStatus(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToUpperInvariant();
    }

    private static string? NormalizeDepartmentFromLocationType(string? locationType)
    {
        var normalized = LocationTypeMapper.ToPermissionKey(locationType);
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    private static string BuildDedupeKey(int orderId, string recipientAuthUserKey, string stageKey)
    {
        return $"TIME_TO_USE:{orderId}:{recipientAuthUserKey.Trim().ToUpperInvariant()}:{stageKey.Trim().ToUpperInvariant()}";
    }

    private static string BuildRecipientDedupeKey(string recipientAuthUserKey, string dedupeKey)
    {
        return $"{recipientAuthUserKey.Trim().ToLowerInvariant()}|{dedupeKey.Trim().ToLowerInvariant()}";
    }

    private DeadlineAlertSettings GetSettings()
    {
        var section = _configuration.GetSection("OrderDeadlineAlerts");
        var enabled = section.GetValue("Enabled", true);
        var pollSeconds = Math.Max(15, section.GetValue("PollSeconds", DefaultPollSeconds));
        var batchSize = Math.Clamp(section.GetValue("BatchSize", DefaultBatchSize), 1, 1000);

        return new DeadlineAlertSettings(enabled, pollSeconds, batchSize);
    }

    private static class OrderDeadlineAlertRules
    {
        public static bool IsSupervisorForDepartment(AppUser user, string departmentName)
        {
            return AccessRoles.IsSupervisorInDepartment(user, departmentName);
        }
    }

    private sealed record DeadlineNotificationDraft(
        string RecipientAuthUserKey,
        int OrderId,
        string OrderNo,
        string Line,
        string CreatedByAuthUserKey,
        string CreatedByName,
        DateTime TimeToUse,
        string Type,
        string Title,
        string Message,
        string DedupeKey);

    private sealed record DeadlineAlertStage(
        string Type,
        string Title,
        string Message,
        string Key);

    private sealed record DeadlineAlertSettings(
        bool Enabled,
        int PollSeconds,
        int BatchSize);
}
