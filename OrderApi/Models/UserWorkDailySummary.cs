using System.ComponentModel.DataAnnotations;

namespace OrderApi.Models;

public class UserWorkDailySummary
{
    public long Id { get; set; }

    public DateOnly SummaryDate { get; set; }

    [Required]
    public string RoleGroup { get; set; } = string.Empty;

    [Required]
    public string MetricType { get; set; } = string.Empty;

    public string UserAuthUserKey { get; set; } = string.Empty;

    public string UserDisplayName { get; set; } = string.Empty;

    public string RoleName { get; set; } = string.Empty;

    public string DepartmentName { get; set; } = string.Empty;

    public int TotalCount { get; set; }

    public int OnTimeCount { get; set; }

    public int LateCount { get; set; }

    public int PendingCount { get; set; }

    public int? AvgDurationSeconds { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
