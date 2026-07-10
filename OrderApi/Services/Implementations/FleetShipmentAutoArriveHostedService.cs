using Microsoft.EntityFrameworkCore;
using OrderApi.Data;
using OrderApi.Domain;
using OrderApi.Dtos;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class FleetShipmentAutoArriveHostedService : BackgroundService
{
    private const int AutoArriveDelayMinutes = 60;
    private const int DefaultPollSeconds = 60;
    private const int DefaultBatchSize = 50;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<FleetShipmentAutoArriveHostedService> _logger;

    public FleetShipmentAutoArriveHostedService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<FleetShipmentAutoArriveHostedService> logger)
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
                    await ProcessDueFleetShipmentsAsync(settings.BatchSize, stoppingToken);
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
                    _logger.LogError(ex, "Fleet shipment auto-arrive processing failed.");
                }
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

    private async Task ProcessDueFleetShipmentsAsync(int batchSize, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var shipmentService = scope.ServiceProvider.GetRequiredService<IOrderItemShipmentService>();

        var cutoff = DateTime.UtcNow.AddMinutes(-AutoArriveDelayMinutes);
        var dueLots = await (
            from lot in context.OrderSubItemPrepareLots.AsNoTracking()
            join subItem in context.OrderSubItems.AsNoTracking()
                on lot.OrderSubItemId equals subItem.Id
            join subOrder in context.OrderSubOrders.AsNoTracking()
                on subItem.OrderSubOrderId equals subOrder.Id
            where lot.ShipmentId != null
                  && lot.ShipmentAt != null
                  && lot.ShipmentAt <= cutoff
                  && lot.Status != PrepareLotStatus.Arrived
                  && subOrder.TransportMode == TransportMode.Fleet
                  && !subOrder.Order!.OrderStepLogs.Any(stepLog =>
                      stepLog.SubOrderId == subOrder.Id &&
                      stepLog.ArriveAt != null)
            orderby lot.ShipmentAt, lot.ShipmentId, lot.LotNo
            select new ShipmentLot(
                lot.ShipmentId!,
                lot.LotNo))
            .Take(batchSize * 10)
            .ToListAsync(cancellationToken);

        if (dueLots.Count == 0)
        {
            return;
        }

        var shipmentLots = dueLots
            .Where(x => !string.IsNullOrWhiteSpace(x.ShipmentId))
            .Select(x => x with { ShipmentId = x.ShipmentId.Trim() })
            .ToList();

        var shipments = shipmentLots
            .GroupBy(x => x.ShipmentId, StringComparer.OrdinalIgnoreCase)
            .Select(group => new ShipmentBatch(
                group.Key,
                group.Select(x => x.LotNo)
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                    .ToList()))
            .Where(x => x.LotNos.Count > 0)
            .Take(batchSize)
            .ToList();

        foreach (var shipment in shipments)
        {
            try
            {
                var result = await shipmentService.ArriveShipmentLotsAsync(
                    shipment.ShipmentId,
                    new ArriveShipmentLotsDto
                    {
                        Lots = shipment.LotNos
                            .Select(lotNo => new CreateShipmentLotDto { LotNo = lotNo })
                            .ToList()
                    });

                if (!result.IsSuccess)
                {
                    _logger.LogWarning(
                        "Auto-arrive failed for shipment {ShipmentId}: {Error}",
                        shipment.ShipmentId,
                        result.ErrorMessage);
                    continue;
                }

                _logger.LogInformation(
                    "Auto-arrived fleet shipment {ShipmentId} after {DelayMinutes} minutes.",
                    shipment.ShipmentId,
                    AutoArriveDelayMinutes);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Auto-arrive crashed for shipment {ShipmentId}.",
                    shipment.ShipmentId);
            }
        }
    }

    private AutoArriveSettings GetSettings()
    {
        var section = _configuration.GetSection("ShipmentAutoArrive");
        var enabled = section.GetValue("Enabled", true);
        var pollSeconds = Math.Max(5, section.GetValue("PollSeconds", DefaultPollSeconds));
        var batchSize = Math.Clamp(section.GetValue("BatchSize", DefaultBatchSize), 1, 500);
        return new AutoArriveSettings(enabled, pollSeconds, batchSize);
    }

    private sealed record AutoArriveSettings(bool Enabled, int PollSeconds, int BatchSize);

    private sealed record ShipmentBatch(string ShipmentId, List<string> LotNos);

    private sealed record ShipmentLot(string ShipmentId, string LotNo);
}
