using System.Text.Json.Serialization;

namespace OrderApi.Dtos;

public class UserActivityTodayDashboardDto
{
    public DateOnly Date { get; set; }
    public int UserCount { get; set; }
    public int TotalOrderCount { get; set; }
    public int TotalActionCount { get; set; }
    public int TotalCreatedOrders { get; set; }
    public int TotalSuccessOrders { get; set; }
    public int TotalLateOrders { get; set; }
    public int TotalNotCompleteOrders { get; set; }
    public int TotalPreparedOrders { get; set; }
    public int TotalCancelledOrders { get; set; }
    public int TotalReceivedLots { get; set; }
    public int TotalManualSentShipments { get; set; }
    public List<UserActivityTodayUserDto> Users { get; set; } = [];
}

public class UserActivityTodayUserDto
{
    public int? UserId { get; set; }
    public string AuthUserKey { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public string DepartmentName { get; set; } = string.Empty;
    public int OrderCount { get; set; }
    public int ActionCount { get; set; }
    public int CreatedOrders { get; set; }
    public int SuccessOrders { get; set; }
    public int LateOrders { get; set; }
    public int NotCompleteOrders { get; set; }
    public int PreparedOrders { get; set; }
    public int CancelledOrders { get; set; }
    public int ReceivedLots { get; set; }
    public int ManualSentShipments { get; set; }
    public DateTime? FirstActionAt { get; set; }
    public DateTime? LastActionAt { get; set; }
    public List<UserActivityActionCountDto> Actions { get; set; } = [];
}

public class UserActivityActionCountDto
{
    public string Action { get; set; } = string.Empty;
    public string ActionStatus { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class OrderOverviewDashboardDto
{
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int TotalOrders { get; set; }
    public int CompletedOnTime { get; set; }
    public int CompletedLate { get; set; }
    public int OrdersNotComplete { get; set; }
    public int AmrOrders { get; set; }
    public int ManualOrders { get; set; }
    public int FleetOrders { get; set; }
    public int CancelOrders { get; set; }
    public List<OrderOverviewStatusCountDto> StatusBreakdown { get; set; } = [];
    public List<OrderOverviewDeliverySystemCountDto> DeliverySplit { get; set; } = [];
    public List<OrderOverviewDailyTrendDto> DailyTrend { get; set; } = [];
    public List<OrderOverviewDailySummaryDto> DailySummaries { get; set; } = [];
}

public class OrderCancelDashboardDto
{
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int TotalOrders { get; set; }
    public int CompletedOnTime { get; set; }
    public int CompletedLate { get; set; }
    public int OrdersNotComplete { get; set; }
    public int AmrOrders { get; set; }
    public int ManualOrders { get; set; }
    public int FleetOrders { get; set; }
    public int CancelOrders { get; set; }
    public List<OrderCancelDailyCountDto> TotalCancelOrders { get; set; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<OrderCancelOrderDetailDto>? DailyCancelOrders { get; set; }
}

public class OrderShipmentDashboardDto
{
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int TotalOrders { get; set; }
    public int CompletedOnTime { get; set; }
    public int CompletedLate { get; set; }
    public int OrdersNotComplete { get; set; }
    public int AmrOrders { get; set; }
    public int ManualOrders { get; set; }
    public int FleetOrders { get; set; }
    public int CancelOrders { get; set; }
    public int TotalShipments { get; set; }
    public int AmrShipments { get; set; }
    public int ManualShipments { get; set; }
    public int FleetShipments { get; set; }
    public List<OrderShipmentDailySummaryDto> DailyShipment { get; set; } = [];
}

public class OrderShipmentTransportModeDashboardDto
{
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int TotalShipments { get; set; }
    public List<OrderShipmentTransportModeDailySummaryDto> DailyTransportModes { get; set; } = [];
}

public class OrderShipmentTransportModeDailySummaryDto
{
    public DateOnly Date { get; set; }
    public int TotalShipments { get; set; }
    public List<OrderShipmentTransportModeCountDto> TransportModes { get; set; } = [];
}

public class OrderShipmentTransportModeCountDto
{
    public string TransportMode { get; set; } = string.Empty;
    public int TotalShipments { get; set; }
    public List<OrderShipmentTransportModeDeliveryByCountDto> DeliveryByBreakdown { get; set; } = [];
}

public class OrderShipmentTransportModeDeliveryByCountDto
{
    public string DeliveryBy { get; set; } = string.Empty;
    public int TotalShipments { get; set; }
}

public class OrderLineDashboardDto
{
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int TotalOrders { get; set; }
    public int CompletedOnTime { get; set; }
    public int CompletedLate { get; set; }
    public int OrdersNotComplete { get; set; }
    public int AmrOrders { get; set; }
    public int ManualOrders { get; set; }
    public int FleetOrders { get; set; }
    public int CancelOrders { get; set; }
    public int LineCount { get; set; }
    public List<OrderLineSummaryDto> Lines { get; set; } = [];
}

public class OrderLineDailyDashboardDto
{
    public string LineName { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int TotalOrders { get; set; }
    public int CompletedOnTime { get; set; }
    public int CompletedLate { get; set; }
    public int OrdersNotComplete { get; set; }
    public int FleetOrders { get; set; }
    public int CancelOrders { get; set; }
    public List<OrderLineDailyCountDto> DailyOrders { get; set; } = [];
}

public class OrderOverviewStatusCountDto
{
    public string Status { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class OrderOverviewDeliverySystemCountDto
{
    public string DeliverySystem { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class OrderOverviewDailyTrendDto
{
    public DateOnly Date { get; set; }
    public int TotalOrders { get; set; }
    public int CompletedOnTime { get; set; }
    public int CompletedLate { get; set; }
    public int OrdersNotComplete { get; set; }
    public int CancelOrders { get; set; }
}

public class OrderOverviewDailySummaryDto
{
    public DateOnly Date { get; set; }
    public int TotalOrders { get; set; }
    public int CompletedOnTime { get; set; }
    public int CompletedLate { get; set; }
    public int OrdersNotComplete { get; set; }
    public List<OrderOverviewStatusCountDto> StatusBreakdown { get; set; } = [];
}

public class OrderCancelOrderDetailDto
{
    public int OrderId { get; set; }
    public string OrderNo { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string CancelBy { get; set; } = string.Empty;
    public DateTime? CancelAt { get; set; }
}

public class OrderCancelDailyCountDto
{
    public DateOnly Date { get; set; }
    public int Count { get; set; }
}

public class OrderShipmentDailySummaryDto
{
    public DateOnly Date { get; set; }
    public int TotalShipments { get; set; }
    public int AmrShipments { get; set; }
    public int ManualShipments { get; set; }
    public int FleetShipments { get; set; }
}

public class OrderLineSummaryDto
{
    public string LineName { get; set; } = string.Empty;
    public int TotalOrders { get; set; }
    public decimal OrdersPerDay { get; set; }
    public List<OrderOverviewStatusCountDto> StatusBreakdown { get; set; } = [];
}

public class OrderLineDailyCountDto
{
    public DateOnly Date { get; set; }
    public int Count { get; set; }
}

public class OrderDepartmentDashboardDto
{
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public int TotalOrders { get; set; }
    public int CompletedOnTime { get; set; }
    public int CompletedLate { get; set; }
    public int OrdersNotComplete { get; set; }
    public int AmrOrders { get; set; }
    public int ManualOrders { get; set; }
    public int FleetOrders { get; set; }
    public int CancelOrders { get; set; }
    public List<OrderDepartmentSummaryDto> Departments { get; set; } = [];
}

public class OrderDepartmentSummaryDto
{
    public string DepartmentName { get; set; } = string.Empty;
    public int UserCount { get; set; }
    public int CreatedOrders { get; set; }
    public int CreatedCompletedOnTime { get; set; }
    public int CreatedCompletedLate { get; set; }
    public int CreatedNotComplete { get; set; }
    public int CreatedCancelled { get; set; }
    public int TotalOrders { get; set; }
    public int SuccessOrders { get; set; }
    public int LateOrders { get; set; }
    public int NotCompleteOrders { get; set; }
    public int PreparedOrders { get; set; }
    public int ManualSentShipments { get; set; }
    public int CancelledOrders { get; set; }
    public int ReceivedLots { get; set; }
    public List<OrderDepartmentUserDto> Users { get; set; } = [];
}

public class OrderDepartmentUserDto
{
    public int? UserId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public int CreatedOrders { get; set; }
    public int CreatedCompletedOnTime { get; set; }
    public int CreatedCompletedLate { get; set; }
    public int CreatedNotComplete { get; set; }
    public int CreatedCancelled { get; set; }
    public int TotalOrders { get; set; }
    public int SuccessOrders { get; set; }
    public int LateOrders { get; set; }
    public int NotCompleteOrders { get; set; }
    public int PreparedOrders { get; set; }
    public int ManualSentShipments { get; set; }
    public int CancelledOrders { get; set; }
    public int ReceivedLots { get; set; }
}
