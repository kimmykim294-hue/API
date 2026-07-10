using System.ComponentModel.DataAnnotations;

namespace OrderApi.Models;

public class OrderDailyOverviewRefreshQueue
{
    [Key]
    public DateOnly SummaryDate { get; set; }

    public DateTime EnqueuedAt { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
