using OrderApi.Models;

namespace OrderApi.Services.Interfaces;

public interface IDashboardEmailDeliveryService
{
    Task<DashboardEmailSendResult> SendDailyOverviewAsync(
        DateOnly? reportDate = null,
        CancellationToken cancellationToken = default);
}
