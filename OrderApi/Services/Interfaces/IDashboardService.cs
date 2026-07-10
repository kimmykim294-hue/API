using OrderApi.Dtos;

namespace OrderApi.Services.Interfaces;

public interface IDashboardService
{
    Task<UserActivityTodayDashboardDto> GetUserActivityTodayAsync(DateOnly? date = null);
    Task<OrderOverviewDashboardDto> GetOrderOverviewAsync(DateOnly? startDate = null, DateOnly? endDate = null);
    Task<List<OrderOverviewDailySummaryDto>> GetOrderOverviewDailySummariesAsync(DateOnly? startDate = null, DateOnly? endDate = null);
    Task<OrderCancelDashboardDto> GetOrderCancelDashboardAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        bool includeDailyCancelOrders = false);
    Task<OrderShipmentDashboardDto> GetOrderShipmentDashboardAsync(DateOnly? startDate = null, DateOnly? endDate = null);
    Task<OrderShipmentTransportModeDashboardDto> GetOrderShipmentTransportModeDashboardAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        string? transportMode = null);
    Task<OrderLineDashboardDto> GetOrderLineDashboardAsync(DateOnly? startDate = null, DateOnly? endDate = null);
    Task<OrderLineDailyDashboardDto> GetOrderLineDailyDashboardAsync(string line, DateOnly? startDate = null, DateOnly? endDate = null);
    Task<OrderDepartmentDashboardDto> GetOrderDepartmentDashboardAsync(
        DateOnly? startDate = null,
        DateOnly? endDate = null,
        string? departmentName = null);
    Task<UserWorkRoleDashboardDto> GetUserWorkRoleDashboardAsync(DateOnly? startDate = null, DateOnly? endDate = null);
}
