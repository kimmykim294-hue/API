namespace OrderApi.Services.Implementations;

public partial class OrderService
{
    private async Task EnqueueOrderReadModelRefreshAsync(int orderId)
    {
        try
        {
            await _orderReadModelDirtyQueueService.EnqueueOrderAsync(orderId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to enqueue order {OrderId} for read-model refresh after commit.", orderId);
        }

        try
        {
            await _orderReadModelRefreshService.RefreshOrderReadModelAsync(orderId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to refresh order {OrderId} read model after commit.", orderId);
        }
    }

    private async Task RefreshOrderReadModelAfterCommitAsync(int orderId)
    {
        try
        {
            await _orderReadModelRefreshService.RefreshOrderReadModelAsync(orderId);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to refresh order {OrderId} read model immediately after commit.", orderId);
        }
    }
}
