using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Models;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class DashboardEmailHostedService : BackgroundService
{
    private static readonly TimeZoneInfo BangkokTimeZone = ResolveBangkokTimeZone();
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<DashboardEmailSettings> _settings;
    private readonly ILogger<DashboardEmailHostedService> _logger;
    private DateOnly? _lastSentDate;

    public DashboardEmailHostedService(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<DashboardEmailSettings> settings,
        ILogger<DashboardEmailHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _settings = settings;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var settings = _settings.CurrentValue;

            try
            {
                if (settings.Enabled)
                {
                    await TrySendOncePerDayAsync(settings, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                if (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogError(ex, "Daily dashboard email job failed.");
                }
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(5, settings.PollSeconds)), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task TrySendOncePerDayAsync(DashboardEmailSettings settings, CancellationToken cancellationToken)
    {
        var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, BangkokTimeZone);
        var scheduledToday = now.Date
            .AddHours(Math.Clamp(settings.SendHour, 0, 23))
            .AddMinutes(Math.Clamp(settings.SendMinute, 0, 59));

        var today = DateOnly.FromDateTime(now);
        if (now < scheduledToday || _lastSentDate == today)
        {
            return;
        }

        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (await context.DashboardEmailSendLogs.AnyAsync(x => x.ScheduleDate == today, cancellationToken))
        {
            _lastSentDate = today;
            _logger.LogInformation("Daily dashboard email already sent for schedule date {Date}.", today);
            return;
        }

        var deliveryService = scope.ServiceProvider.GetRequiredService<IDashboardEmailDeliveryService>();
        var result = await deliveryService.SendDailyOverviewAsync(null, cancellationToken);

        context.DashboardEmailSendLogs.Add(new DashboardEmailSendLog
        {
            ScheduleDate = today,
            ReportDate = result.ReportDate,
            Subject = result.Subject,
            ToEmails = result.ToEmails,
            CcEmails = result.CcEmails,
            SentAtUtc = result.SentAtUtc,
            CreatedAtUtc = DateTime.UtcNow
        });

        await context.SaveChangesAsync(cancellationToken);
        _lastSentDate = today;

        _logger.LogInformation("Daily dashboard email sent for schedule date {Date}.", today);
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
}
