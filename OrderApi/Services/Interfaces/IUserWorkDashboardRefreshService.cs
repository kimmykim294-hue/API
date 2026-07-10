namespace OrderApi.Services.Interfaces;

public interface IUserWorkDashboardRefreshService
{
    Task RefreshDatesAsync(IEnumerable<DateOnly> summaryDates, CancellationToken cancellationToken = default);
}
