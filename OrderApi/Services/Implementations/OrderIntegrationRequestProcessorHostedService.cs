using Microsoft.Extensions.Hosting;
using OrderApi.Services.Interfaces;

namespace OrderApi.Services.Implementations;

public class OrderIntegrationRequestProcessorHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OrderIntegrationRequestProcessorHostedService> _logger;

    public OrderIntegrationRequestProcessorHostedService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<OrderIntegrationRequestProcessorHostedService> logger)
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
                    await ProcessPendingAsync(settings.BatchSize, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Order integration request processing failed.");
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

    private async Task ProcessPendingAsync(int batchSize, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var processor = scope.ServiceProvider.GetRequiredService<IOrderIntegrationRequestProcessorService>();

        var result = await processor.ProcessPendingSubmitPreparingRequestsAsync(batchSize, cancellationToken);
        if (!result.IsSuccess)
        {
            _logger.LogWarning("Order integration request batch processing returned: {Error}", result.ErrorMessage);
        }
    }

    private ProcessingSettings GetSettings()
    {
        var section = _configuration.GetSection("OrderIntegrationRequestProcessing");
        var enabled = section.GetValue("Enabled", true);
        var pollSeconds = Math.Max(1, section.GetValue("PollSeconds", 10));
        var batchSize = Math.Clamp(section.GetValue("BatchSize", 25), 1, 100);
        return new ProcessingSettings(enabled, pollSeconds, batchSize);
    }

    private sealed record ProcessingSettings(bool Enabled, int PollSeconds, int BatchSize);
}
