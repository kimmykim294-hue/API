namespace OrderApi.Services.Interfaces;

public interface IOrderDailyOverviewRefreshService
{
    Task RefreshDateAsync(DateOnly summaryDate, CancellationToken cancellationToken = default);

    Task RefreshDatesAsync(IEnumerable<DateOnly> summaryDates, CancellationToken cancellationToken = default);
}
