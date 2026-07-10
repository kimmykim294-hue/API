using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Models;
using OrderApi.Services.Common;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class SubOrderAutoCancelHostedService : BackgroundService
{
    private const int DefaultPollSeconds = 300;
    private const int DefaultBatchSize = 100;
    private const int DefaultInactivityHours = 3;
    private const string SystemActor = "SYSTEM";

    private static readonly string[] AutoCancelableStatuses =
    [
        OrderStatusMapper.ToDb(OrderStatus.ORDER_PLACED),
        OrderStatusMapper.ToDb(OrderStatus.PREPARING)
    ];

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<SubOrderAutoCancelHostedService> _logger;

    public SubOrderAutoCancelHostedService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<SubOrderAutoCancelHostedService> logger)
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
                    await ProcessDueSubOrdersAsync(settings, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Sub order auto-cancel processing failed.");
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

    private async Task ProcessDueSubOrdersAsync(AutoCancelSettings settings, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var dirtyQueue = scope.ServiceProvider.GetRequiredService<IOrderReadModelDirtyQueueService>();
        var readModelRefresh = scope.ServiceProvider.GetRequiredService<IOrderReadModelRefreshService>();

        var now = DateTime.UtcNow;
        var inactiveCutoff = now.AddHours(-settings.InactivityHours);

        var dueSubOrders = await context.OrderSubOrders
            .AsSplitQuery()
            .Include(x => x.Order)
                .ThenInclude(x => x!.SubOrders)
            .Include(x => x.SubItems)
                .ThenInclude(x => x.PrepareLots)
            .Where(x => AutoCancelableStatuses.Contains(x.CurrentStatus))
            .Where(x => !x.ShipmentAt.HasValue)
            .Where(x => (x.TimeToUse ?? x.Order!.TimeToUse) != null &&
                        (x.TimeToUse ?? x.Order!.TimeToUse) <= now)
            .Where(x => (x.LastActivityAt ?? x.UpdatedAt) <= inactiveCutoff)
            .Where(x => !x.SubItems.Any(item =>
                item.PrepareLots.Any(lot =>
                    lot.ShipmentAt.HasValue ||
                    (lot.ShipmentId != null && lot.ShipmentId != string.Empty))))
            .OrderBy(x => x.LastActivityAt ?? x.UpdatedAt)
            .ThenBy(x => x.Id)
            .Take(settings.BatchSize)
            .ToListAsync(cancellationToken);

        if (dueSubOrders.Count == 0)
        {
            return;
        }

        var cancelReason = $"Auto-cancelled because TimeToUse passed and no activity for {settings.InactivityHours} hours.";
        foreach (var subOrder in dueSubOrders)
        {
            if (!ShouldAutoCancel(subOrder, now, inactiveCutoff))
            {
                continue;
            }

            subOrder.CurrentStatus = OrderStatusMapper.ToDb(OrderStatus.CANCEL);
            subOrder.CancelByAuthUserKey = SystemActor;
            subOrder.CancelByName = SystemActor;
            subOrder.CancelAt = now;
            subOrder.CancelReason = cancelReason;
            subOrder.CompleteAt = now;
            subOrder.LastActivityAt = now;
            subOrder.UpdatedAt = now;
        }

        var changedOrderIds = dueSubOrders
            .Where(x => x.CurrentStatus == OrderStatusMapper.ToDb(OrderStatus.CANCEL) &&
                        x.CancelAt == now)
            .Select(x => x.OrderId)
            .Distinct()
            .ToList();

        if (changedOrderIds.Count == 0)
        {
            return;
        }

        foreach (var orderId in changedOrderIds)
        {
            await OrderParentStatusSyncer.SyncAsync(context, orderId, cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
        await dirtyQueue.EnqueueOrdersAsync(changedOrderIds);

        foreach (var orderId in changedOrderIds)
        {
            await readModelRefresh.RefreshOrderReadModelAsync(orderId);
        }

        _logger.LogInformation(
            "Auto-cancelled {SubOrderCount} inactive sub orders across {OrderCount} orders.",
            dueSubOrders.Count(x => x.CurrentStatus == OrderStatusMapper.ToDb(OrderStatus.CANCEL) && x.CancelAt == now),
            changedOrderIds.Count);
    }

    private static bool ShouldAutoCancel(OrderSubOrder subOrder, DateTime now, DateTime inactiveCutoff)
    {
        var effectiveTimeToUse = subOrder.TimeToUse ?? subOrder.Order?.TimeToUse;
        if (!effectiveTimeToUse.HasValue || effectiveTimeToUse.Value > now)
        {
            return false;
        }

        if (!AutoCancelableStatuses.Contains(subOrder.CurrentStatus))
        {
            return false;
        }

        if (subOrder.ShipmentAt.HasValue)
        {
            return false;
        }

        if ((subOrder.LastActivityAt ?? subOrder.UpdatedAt) > inactiveCutoff)
        {
            return false;
        }

        return !subOrder.SubItems.Any(item =>
            item.PrepareLots.Any(lot =>
                lot.ShipmentAt.HasValue ||
                !string.IsNullOrWhiteSpace(lot.ShipmentId)));
    }

    private AutoCancelSettings GetSettings()
    {
        var section = _configuration.GetSection("SubOrderAutoCancel");
        var enabled = section.GetValue("Enabled", true);
        var pollSeconds = Math.Max(30, section.GetValue("PollSeconds", DefaultPollSeconds));
        var batchSize = Math.Clamp(section.GetValue("BatchSize", DefaultBatchSize), 1, 500);
        var inactivityHours = Math.Max(1, section.GetValue("InactivityHours", DefaultInactivityHours));
        return new AutoCancelSettings(enabled, pollSeconds, batchSize, inactivityHours);
    }

    private sealed record AutoCancelSettings(
        bool Enabled,
        int PollSeconds,
        int BatchSize,
        int InactivityHours);
}
