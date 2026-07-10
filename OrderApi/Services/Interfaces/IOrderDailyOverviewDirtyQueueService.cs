namespace OrderApi.Services.Interfaces;

public interface IOrderDailyOverviewDirtyQueueService
{
    Task EnqueueDateAsync(DateOnly summaryDate, CancellationToken cancellationToken = default);

    Task EnqueueDatesAsync(IEnumerable<DateOnly> summaryDates, CancellationToken cancellationToken = default);
}
