using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class OrderDailyOverviewRefreshHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OrderDailyOverviewRefreshHostedService> _logger;
    private bool _recentDaysSeedCompleted;

    public OrderDailyOverviewRefreshHostedService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<OrderDailyOverviewRefreshHostedService> logger)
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
                    if (!_recentDaysSeedCompleted)
                    {
                        await EnqueueRecentDaysAsync(settings.SeedRecentDays, stoppingToken);
                        _recentDaysSeedCompleted = true;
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

                _logger.LogError(ex, "Order daily overview summary refresh failed.");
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

    private async Task EnqueueRecentDaysAsync(int seedRecentDays, CancellationToken cancellationToken)
    {
        if (seedRecentDays <= 0)
        {
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        var queueService = scope.ServiceProvider.GetRequiredService<IOrderDailyOverviewDirtyQueueService>();
        var today = GetBangkokToday();
        var dates = Enumerable.Range(0, seedRecentDays)
            .Select(offset => today.AddDays(-offset))
            .ToList();

        await queueService.EnqueueDatesAsync(dates, cancellationToken);
    }

    private async Task RefreshNextBatchAsync(int batchSize, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var refreshService = scope.ServiceProvider.GetRequiredService<IOrderDailyOverviewRefreshService>();
        var processStartedAt = DateTime.UtcNow;

        var queueEntries = await context.OrderDailyOverviewRefreshQueues
            .AsNoTracking()
            .OrderBy(x => x.EnqueuedAt)
            .Take(batchSize)
            .ToListAsync(cancellationToken);

        if (queueEntries.Count == 0)
        {
            return;
        }

        var dates = queueEntries
            .Select(x => x.SummaryDate)
            .Distinct()
            .ToList();

        await refreshService.RefreshDatesAsync(dates, cancellationToken);

        await context.OrderDailyOverviewRefreshQueues
            .Where(x => dates.Contains(x.SummaryDate) && x.UpdatedAt <= processStartedAt)
            .ExecuteDeleteAsync(cancellationToken);

        _logger.LogDebug(
            "Order daily overview summary refreshed {ProcessedCount} dates.",
            dates.Count);
    }

    private DirtyQueueSettings GetSettings()
    {
        var section = _configuration.GetSection("OrderDailyOverviewRefresh");
        var enabled = section.GetValue("Enabled", true);
        var pollSeconds = Math.Max(1, section.GetValue("PollSeconds", 10));
        var batchSize = Math.Clamp(section.GetValue("BatchSize", 10), 1, 100);
        var seedRecentDays = Math.Clamp(section.GetValue("SeedRecentDays", 30), 0, 365);
        return new DirtyQueueSettings(enabled, pollSeconds, batchSize, seedRecentDays);
    }

    private static DateOnly GetBangkokToday()
    {
        var timeZone = ResolveBangkokTimeZone();
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone));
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

    private sealed record DirtyQueueSettings(bool Enabled, int PollSeconds, int BatchSize, int SeedRecentDays);
}
