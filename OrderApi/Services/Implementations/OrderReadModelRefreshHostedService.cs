using Microsoft.EntityFrameworkCore;
using OrderApi.Domain;
using OrderApi.Data;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class OrderReadModelRefreshHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OrderReadModelRefreshHostedService> _logger;
    private bool _missingReadModelBackfillCompleted;

    public OrderReadModelRefreshHostedService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<OrderReadModelRefreshHostedService> logger)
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
                    if (!_missingReadModelBackfillCompleted)
                    {
                        var queuedMissingReadModels = await EnqueueMissingOrStaleReadModelsAsync(settings.SeedMissingBatchSize, stoppingToken);
                        _missingReadModelBackfillCompleted = !queuedMissingReadModels;
                    }

                    await RefreshNextBatchAsync(settings.BatchSize, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                if (stoppingToken.IsCancellationRequested)
                {
                    break;
                }

                _logger.LogError(ex, "Order read model dirty queue refresh failed.");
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

    private async Task<bool> EnqueueMissingOrStaleReadModelsAsync(int batchSize, CancellationToken cancellationToken)
    {
        if (batchSize <= 0)
        {
            return false;
        }

        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var queueService = scope.ServiceProvider.GetRequiredService<IOrderReadModelDirtyQueueService>();

        var repairOrderIds = await context.Orders
            .AsNoTracking()
            .Where(x =>
                x.SummarySnapshot == null ||
                x.SummarySnapshot.OrderNo == string.Empty ||
                x.SummarySnapshot.WONo == string.Empty ||
                x.SummarySnapshot.Model == string.Empty ||
                x.SummarySnapshot.CreatedByName == string.Empty ||
                x.SummarySnapshot.ShipmentRoundsJson == string.Empty ||
                x.SummarySnapshot.SearchText == string.Empty ||
                x.TimelineSnapshot == null ||
                x.SearchSnapshot == null ||
                (x.CurrentStatus == OrderStatusMapper.ToDb(OrderStatus.CANCEL) &&
                 (x.TimelineSnapshot.CancelAt == null ||
                  x.TimelineSnapshot.CancelByName == null ||
                  x.TimelineSnapshot.CancelReason == null)))
            .OrderBy(x => x.Id)
            .Select(x => x.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (repairOrderIds.Count == 0)
        {
            return false;
        }

        await queueService.EnqueueOrdersAsync(repairOrderIds, cancellationToken);

        _logger.LogDebug(
            "Order read model repair queued {QueuedCount} orders with missing or stale snapshots.",
            repairOrderIds.Count);

        return true;
    }

    private async Task RefreshNextBatchAsync(int batchSize, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var refreshService = scope.ServiceProvider.GetRequiredService<IOrderReadModelRefreshService>();
        var lotStateSyncService = scope.ServiceProvider.GetRequiredService<IOrderLotStateSyncService>();
        var dailyOverviewQueueService = scope.ServiceProvider.GetRequiredService<IOrderDailyOverviewDirtyQueueService>();
        var processStartedAt = DateTime.UtcNow;

        var queueEntries = await context.OrderReadModelRefreshQueues
            .AsNoTracking()
            .OrderBy(x => x.EnqueuedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (queueEntries.Count == 0)
        {
            return;
        }

        var orderIds = queueEntries
            .Select(x => x.OrderId)
            .Distinct()
            .ToList();

        var syncedOrderIds = await lotStateSyncService.SyncOrdersAsync(orderIds, cancellationToken: cancellationToken);
        var refreshOrderIds = orderIds
            .Concat(syncedOrderIds)
            .Distinct()
            .ToList();

        await refreshService.RefreshOrderReadModelsAsync(refreshOrderIds, cancellationToken);

        var affectedDates = await context.OrderSummarySnapshots
            .AsNoTracking()
            .Where(x => refreshOrderIds.Contains(x.OrderId))
            .Select(x => x.CreatedAt)
            .ToListAsync(cancellationToken);

        await dailyOverviewQueueService.EnqueueDatesAsync(
            affectedDates.Select(ToBangkokDate),
            cancellationToken);

        await context.OrderReadModelRefreshQueues
            .Where(x => orderIds.Contains(x.OrderId) && x.UpdatedAt <= processStartedAt)
            .ExecuteDeleteAsync(cancellationToken);

        _logger.LogDebug(
            "Order read model dirty queue refreshed {ProcessedCount} orders.",
            refreshOrderIds.Count);
    }

    private DirtyQueueSettings GetSettings()
    {
        var section = _configuration.GetSection("OrderReadModelRefresh");
        var enabled = section.GetValue("Enabled", true);
        var pollSeconds = Math.Max(1, section.GetValue("PollSeconds", 5));
        var batchSize = Math.Clamp(section.GetValue("BatchSize", 100), 1, 1000);
        var seedMissingBatchSize = Math.Clamp(section.GetValue("SeedMissingBatchSize", 100), 0, 1000);
        return new DirtyQueueSettings(enabled, pollSeconds, batchSize, seedMissingBatchSize);
    }

    private static DateOnly ToBangkokDate(DateTime utcDateTime)
    {
        var utc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utc, ResolveBangkokTimeZone()));
    }

    private static TimeZoneInfo ResolveBangkokTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Bangkok");
        }
    }

    private sealed record DirtyQueueSettings(bool Enabled, int PollSeconds, int BatchSize, int SeedMissingBatchSize);
}
