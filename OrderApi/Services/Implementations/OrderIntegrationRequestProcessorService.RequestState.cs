using Microsoft.EntityFrameworkCore;
using OrderApi.Domain;
using OrderApi.Models;

namespace OrderApi.Services.Implementations;

public partial class OrderIntegrationRequestProcessorService
{
    private async Task<bool> TryClaimRequestAsync(OrderIntegrationRequest request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var staleThreshold = now.AddMinutes(-ProcessingStaleMinutes);

        var updatedCount = await _context.OrderIntegrationRequests
            .Where(x =>
                x.Id == request.Id &&
                (
                    x.Status == OrderIntegrationRequestStatuses.Pending ||
                    (x.Status == OrderIntegrationRequestStatuses.Processing && x.LockedAt != null && x.LockedAt <= staleThreshold)
                ))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, OrderIntegrationRequestStatuses.Processing)
                .SetProperty(x => x.LockedAt, now)
                .SetProperty(x => x.UpdatedAt, now)
                .SetProperty(x => x.AttemptCount, x => x.AttemptCount + 1), cancellationToken);

        return updatedCount > 0;
    }

    private async Task EnqueueOrderRefreshSafelyAsync(int orderId, CancellationToken cancellationToken)
    {
        try
        {
            await _orderReadModelDirtyQueueService.EnqueueOrderAsync(orderId, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to enqueue order {OrderId} for read model refresh after integration processing.", orderId);
        }
    }

    private async Task RefreshOrderReadModelSafelyAsync(int orderId, CancellationToken cancellationToken)
    {
        try
        {
            await _orderReadModelRefreshService.RefreshOrderReadModelAsync(orderId, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to refresh order {OrderId} read model after integration processing.", orderId);
        }
    }

    private async Task MarkRequestFailedAsync(int requestId, string errorMessage, CancellationToken cancellationToken)
    {
        await _context.OrderIntegrationRequests
            .Where(x => x.Id == requestId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, OrderIntegrationRequestStatuses.Failed)
                .SetProperty(x => x.LastErrorMessage, errorMessage)
                .SetProperty(x => x.LockedAt, (DateTime?)null)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow), cancellationToken);
    }

    private async Task MarkWarehouseSucceededAsync(int requestId, CancellationToken cancellationToken)
    {
        await _context.OrderIntegrationRequests
            .Where(x => x.Id == requestId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.WarehouseStatus, OrderIntegrationRequestStatuses.Succeeded)
                .SetProperty(x => x.WarehouseCompletedAt, DateTime.UtcNow)
                .SetProperty(x => x.WarehouseLockedAt, (DateTime?)null)
                .SetProperty(x => x.WarehouseLastErrorMessage, (string?)null)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow), cancellationToken);
    }

    private async Task MarkWarehouseRetryAsync(int requestId, string errorMessage, CancellationToken cancellationToken)
    {
        var attemptCount = await _context.OrderIntegrationRequests
            .AsNoTracking()
            .Where(x => x.Id == requestId)
            .Select(x => (int?)x.WarehouseAttemptCount)
            .FirstOrDefaultAsync(cancellationToken);

        if (attemptCount == null)
        {
            return;
        }

        await _context.OrderIntegrationRequests
            .Where(x => x.Id == requestId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.WarehouseStatus, OrderIntegrationRequestStatuses.Failed)
                .SetProperty(x => x.WarehouseLastErrorMessage, errorMessage)
                .SetProperty(x => x.WarehouseLockedAt, (DateTime?)null)
                .SetProperty(x => x.WarehouseCompletedAt, (DateTime?)null)
                .SetProperty(x => x.WarehouseAttemptCount, x => x.WarehouseAttemptCount + 1)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow), cancellationToken);
    }

    private async Task MarkTmsSucceededAsync(int requestId, CancellationToken cancellationToken)
    {
        await _context.OrderIntegrationRequests
            .Where(x => x.Id == requestId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.TmsStatus, OrderIntegrationRequestStatuses.Succeeded)
                .SetProperty(x => x.TmsCompletedAt, DateTime.UtcNow)
                .SetProperty(x => x.TmsLockedAt, (DateTime?)null)
                .SetProperty(x => x.TmsLastErrorMessage, (string?)null)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow), cancellationToken);
    }

    private async Task MarkTmsRetryAsync(int requestId, string errorMessage, CancellationToken cancellationToken)
    {
        var attemptCount = await _context.OrderIntegrationRequests
            .AsNoTracking()
            .Where(x => x.Id == requestId)
            .Select(x => (int?)x.TmsAttemptCount)
            .FirstOrDefaultAsync(cancellationToken);

        if (attemptCount == null)
        {
            return;
        }

        await _context.OrderIntegrationRequests
            .Where(x => x.Id == requestId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.TmsStatus, OrderIntegrationRequestStatuses.Failed)
                .SetProperty(x => x.TmsLastErrorMessage, errorMessage)
                .SetProperty(x => x.TmsLockedAt, (DateTime?)null)
                .SetProperty(x => x.TmsCompletedAt, (DateTime?)null)
                .SetProperty(x => x.TmsAttemptCount, x => x.TmsAttemptCount + 1)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow), cancellationToken);
    }

    private async Task MarkRequestRetryAsync(int requestId, string errorMessage, CancellationToken cancellationToken)
    {
        var attemptCount = await _context.OrderIntegrationRequests
            .AsNoTracking()
            .Where(x => x.Id == requestId)
            .Select(x => (int?)x.AttemptCount)
            .FirstOrDefaultAsync(cancellationToken);

        if (attemptCount == null)
        {
            return;
        }

        await _context.OrderIntegrationRequests
            .Where(x => x.Id == requestId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, OrderIntegrationRequestStatuses.Failed)
                .SetProperty(x => x.LastErrorMessage, errorMessage)
                .SetProperty(x => x.LockedAt, (DateTime?)null)
                .SetProperty(x => x.CompletedAt, (DateTime?)null)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow), cancellationToken);
    }

    private async Task MarkRequestSucceededAsync(int requestId, CancellationToken cancellationToken)
    {
        await _context.OrderIntegrationRequests
            .Where(x => x.Id == requestId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, OrderIntegrationRequestStatuses.Succeeded)
                .SetProperty(x => x.CompletedAt, DateTime.UtcNow)
                .SetProperty(x => x.LastErrorMessage, (string?)null)
                .SetProperty(x => x.LockedAt, (DateTime?)null)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow), cancellationToken);
    }
}
