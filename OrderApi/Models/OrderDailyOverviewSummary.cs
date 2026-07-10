using System.ComponentModel.DataAnnotations;

namespace OrderApi.Models;

public class OrderDailyOverviewSummary
{
    [Key]
    public DateOnly SummaryDate { get; set; }

    public int TotalOrders { get; set; }

    public int CompletedOnTime { get; set; }

    public int CompletedLate { get; set; }

    public int OrdersNotComplete { get; set; }

    public int AmrOrders { get; set; }

    public int ManualOrders { get; set; }

    public int TotalDeliveryRounds { get; set; }

    public int OrderPlacedCount { get; set; }

    public int PreparingCount { get; set; }

    public int ShipmentCount { get; set; }

    public int ShipmentPartialCount { get; set; }

    public int CompleteCount { get; set; }

    public int CancelCount { get; set; }

    public int RejectCount { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
